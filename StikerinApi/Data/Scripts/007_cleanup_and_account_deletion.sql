-- File cleanup (FileCleanupWorker) and account deletion. See 002_users_stored_procedures.sql for the conventions.
--
-- Deleted packs are kept forever as tombstones so devices that were offline still learn about the delete.
-- Only their content goes away: stickers are removed on delete, and from now on the tray reference is
-- cleared too, so the files of a deleted pack become unreferenced and are cleaned up.

-- Lookups used by fn_files_is_referenced.
CREATE INDEX IF NOT EXISTS ix_packs_tray_file_id
    ON public.packs (tray_file_id)
    WHERE tray_file_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS ix_stickers_source_file_id
    ON public.stickers (source_file_id)
    WHERE source_file_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS ix_stickers_mask_file_id
    ON public.stickers (mask_file_id)
    WHERE mask_file_id IS NOT NULL;

CREATE OR REPLACE FUNCTION public.sp_packs_soft_delete(
    p_id uuid,
    p_user_id uuid,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.packs
LANGUAGE plpgsql
AS $$
BEGIN
    RETURN QUERY
        UPDATE public.packs pk
        SET version          = pk.version + 1,
            tray_file_id     = NULL,
            utc_deleted_date = p_utc_updated_date,
            updated_by_id    = p_updated_by_id,
            utc_updated_date = p_utc_updated_date
        WHERE pk.id = p_id
          AND pk.user_id = p_user_id
          AND pk.utc_deleted_date IS NULL
        RETURNING pk.*;

    IF FOUND THEN
        DELETE FROM public.stickers s
        WHERE s.pack_id = p_id;
    END IF;
END;
$$;

-- Tombstones created before this script still point to their tray file.
UPDATE public.packs
SET tray_file_id = NULL
WHERE utc_deleted_date IS NOT NULL
  AND tray_file_id IS NOT NULL;

-- True when a pack or sticker of the user still points to the file: as tray, source or mask, or as
-- fileId / maskFileId of a layer object. Layer ids are compared lowercase because the app writes them.
CREATE OR REPLACE FUNCTION public.fn_files_is_referenced(p_file_id uuid, p_user_id uuid)
RETURNS boolean
LANGUAGE sql
STABLE
AS $$
    SELECT EXISTS (SELECT 1 FROM public.packs pk WHERE pk.tray_file_id = p_file_id)
        OR EXISTS (SELECT 1 FROM public.stickers s WHERE s.source_file_id = p_file_id)
        OR EXISTS (SELECT 1 FROM public.stickers s WHERE s.mask_file_id = p_file_id)
        OR EXISTS (
            SELECT 1
            FROM public.stickers s
            JOIN public.packs pk ON pk.id = s.pack_id
            CROSS JOIN LATERAL jsonb_array_elements(s.layers) AS layer
            WHERE pk.user_id = p_user_id
              AND jsonb_typeof(layer) = 'object'
              AND (lower(layer ->> 'fileId') = p_file_id::text
                   OR lower(layer ->> 'maskFileId') = p_file_id::text));
$$;

-- Files that can go:
--   * pending files not touched since p_utc_pending_before (the upload was abandoned),
--   * confirmed files not touched since p_utc_unreferenced_before that nothing points to any more.
-- "Touched" is the last create/update of the row; asking to upload the same bytes again touches it.
CREATE OR REPLACE FUNCTION public.sp_files_get_cleanup_candidates(
    p_utc_pending_before timestamptz,
    p_utc_unreferenced_before timestamptz,
    p_limit integer)
RETURNS SETOF public.files
LANGUAGE sql
STABLE
AS $$
    SELECT f.*
    FROM public.files f
    WHERE (f.status = 'pending'
           AND coalesce(f.utc_updated_date, f.utc_created_date) < p_utc_pending_before)
       OR (f.status = 'confirmed'
           AND coalesce(f.utc_updated_date, f.utc_created_date) < p_utc_unreferenced_before
           AND NOT public.fn_files_is_referenced(f.id, f.user_id))
    ORDER BY coalesce(f.utc_updated_date, f.utc_created_date), f.id
    LIMIT p_limit;
$$;

-- Deletes one file row if it is still a cleanup candidate (the same rules, checked again at delete time),
-- and gives its bytes back to the user's quota when it was confirmed. Returns the deleted row, or no row.
-- The caller deletes the object from the bucket afterwards.
CREATE OR REPLACE FUNCTION public.sp_files_delete_unused(
    p_id uuid,
    p_user_id uuid,
    p_utc_pending_before timestamptz,
    p_utc_unreferenced_before timestamptz,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.files
LANGUAGE plpgsql
AS $$
DECLARE
    v_file public.files%ROWTYPE;
BEGIN
    DELETE FROM public.files f
    WHERE f.id = p_id
      AND f.user_id = p_user_id
      AND ((f.status = 'pending'
            AND coalesce(f.utc_updated_date, f.utc_created_date) < p_utc_pending_before)
           OR (f.status = 'confirmed'
               AND coalesce(f.utc_updated_date, f.utc_created_date) < p_utc_unreferenced_before
               AND NOT public.fn_files_is_referenced(f.id, f.user_id)))
    RETURNING f.* INTO v_file;

    IF NOT FOUND THEN
        RETURN;
    END IF;

    IF v_file.status = 'confirmed' THEN
        UPDATE public.users u
        SET used_bytes       = greatest(0, u.used_bytes - v_file.size_bytes),
            updated_by_id    = p_updated_by_id,
            utc_updated_date = p_utc_updated_date
        WHERE u.id = p_user_id;
    END IF;

    RETURN NEXT v_file;
END;
$$;

-- Marks a file as used again (e.g. the phone was told the bytes are already uploaded), which restarts
-- its cleanup grace period. Returns the updated row, or no row.
CREATE OR REPLACE FUNCTION public.sp_files_touch(
    p_id uuid,
    p_user_id uuid,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.files
LANGUAGE sql
AS $$
    UPDATE public.files
    SET updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND user_id = p_user_id
    RETURNING *;
$$;

-- Deletes the user and, through ON DELETE CASCADE, their packs, stickers and file rows.
-- Returns the number of deleted users (0 or 1). The caller deletes the objects from the bucket.
CREATE OR REPLACE FUNCTION public.sp_users_delete(p_id uuid)
RETURNS integer
LANGUAGE sql
AS $$
    WITH deleted AS (
        DELETE FROM public.users
        WHERE id = p_id
        RETURNING 1
    )
    SELECT count(*)::integer
    FROM deleted;
$$;
