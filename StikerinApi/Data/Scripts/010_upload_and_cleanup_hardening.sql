-- Hardening after review. See 002_users_stored_procedures.sql for the conventions.
--
--  * Uploads go to a separate upload key (uploads/{user}/{file}). On confirm the API copies the object to
--    a new final key that no upload URL is ever signed for, so a confirmed file cannot be overwritten.
--  * Confirm only succeeds for the size the API checked in the bucket.
--  * Pending uploads count against the quota while their upload URL is valid.
--  * A pack save locks the files it points to, so the cleanup job cannot delete them at the same moment.
--  * Objects to delete go through a queue (public.storage_deletions), written in the same transaction as
--    the rows they belonged to, and retried until the bucket confirms the delete.
--  * The sync cursor is a per-user change counter instead of a time, so no change is ever skipped.

-- ---------------------------------------------------------------------------------------------------------
-- Sync cursor: a per-user change counter.
-- ---------------------------------------------------------------------------------------------------------

-- Last change number handed out for the user's packs.
ALTER TABLE public.users
    ADD COLUMN IF NOT EXISTS change_seq bigint NOT NULL DEFAULT 0;

-- The user's change number of the pack's last create, update or delete.
ALTER TABLE public.packs
    ADD COLUMN IF NOT EXISTS change_seq bigint NOT NULL DEFAULT 0;

-- Existing packs get numbers in the order they last changed.
WITH numbered AS (
    SELECT pk.id,
           row_number() OVER (PARTITION BY pk.user_id
                              ORDER BY coalesce(pk.utc_updated_date, pk.utc_created_date), pk.id) AS seq
    FROM public.packs pk
)
UPDATE public.packs pk
SET change_seq = n.seq
FROM numbered n
WHERE n.id = pk.id
  AND pk.change_seq = 0;

UPDATE public.users u
SET change_seq = greatest(u.change_seq,
                          coalesce((SELECT max(pk.change_seq) FROM public.packs pk WHERE pk.user_id = u.id), 0));

CREATE INDEX IF NOT EXISTS ix_packs_user_id_change_seq
    ON public.packs (user_id, change_seq);

-- Hands out the user's next change number. The user row stays locked until the transaction ends, so the
-- user's changes commit in the order of their numbers: a reader that has seen number N has seen every
-- change numbered below N.
CREATE OR REPLACE FUNCTION public.fn_users_next_change_seq(p_user_id uuid)
RETURNS bigint
LANGUAGE sql
AS $$
    UPDATE public.users
    SET change_seq = change_seq + 1
    WHERE id = p_user_id
    RETURNING change_seq;
$$;

CREATE OR REPLACE FUNCTION public.sp_packs_create(
    p_id uuid,
    p_user_id uuid,
    p_name text,
    p_author text,
    p_is_animated boolean,
    p_tray_file_id uuid,
    p_created_by_id uuid,
    p_utc_created_date timestamptz)
RETURNS SETOF public.packs
LANGUAGE sql
AS $$
    INSERT INTO public.packs (id, user_id, name, author, is_animated, tray_file_id, version, change_seq, created_by_id, utc_created_date)
    VALUES (p_id, p_user_id, p_name, p_author, p_is_animated, p_tray_file_id, 1,
            public.fn_users_next_change_seq(p_user_id), p_created_by_id, p_utc_created_date)
    ON CONFLICT (id) DO NOTHING
    RETURNING *;
$$;

CREATE OR REPLACE FUNCTION public.sp_packs_update(
    p_id uuid,
    p_user_id uuid,
    p_version integer,
    p_name text,
    p_author text,
    p_is_animated boolean,
    p_tray_file_id uuid,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.packs
LANGUAGE sql
AS $$
    UPDATE public.packs
    SET name             = p_name,
        author           = p_author,
        is_animated      = p_is_animated,
        tray_file_id     = p_tray_file_id,
        version          = version + 1,
        change_seq       = public.fn_users_next_change_seq(p_user_id),
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND user_id = p_user_id
      AND version = p_version
      AND utc_deleted_date IS NULL
    RETURNING *;
$$;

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
            change_seq       = public.fn_users_next_change_seq(p_user_id),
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

-- p_since_change_seq null: every live pack. Set: every pack changed after that change number, deleted
-- ones included.
CREATE OR REPLACE FUNCTION public.sp_packs_get_changes(p_user_id uuid, p_since_change_seq bigint)
RETURNS SETOF public.packs
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.packs
    WHERE user_id = p_user_id
      AND ((p_since_change_seq IS NULL AND utc_deleted_date IS NULL)
           OR change_seq > p_since_change_seq)
    ORDER BY change_seq, id;
$$;

-- The stickers of the live packs that sp_packs_get_changes returns for the same arguments.
CREATE OR REPLACE FUNCTION public.sp_stickers_get_changes(p_user_id uuid, p_since_change_seq bigint)
RETURNS SETOF public.stickers
LANGUAGE sql
STABLE
AS $$
    SELECT s.*
    FROM public.stickers s
    JOIN public.packs pk ON pk.id = s.pack_id
    WHERE pk.user_id = p_user_id
      AND pk.utc_deleted_date IS NULL
      AND (p_since_change_seq IS NULL OR pk.change_seq > p_since_change_seq)
    ORDER BY s.pack_id, s.ord;
$$;

DROP FUNCTION IF EXISTS public.sp_packs_get_changed_since(uuid, timestamptz);
DROP FUNCTION IF EXISTS public.sp_stickers_get_changed_since(uuid, timestamptz);

-- ---------------------------------------------------------------------------------------------------------
-- Objects waiting to be deleted from the bucket.
-- ---------------------------------------------------------------------------------------------------------

-- object_key is a full key, or a key prefix when is_prefix is true (e.g. every object of a deleted user).
-- A row is due from utc_due_date on and stays until the delete succeeds.
CREATE TABLE IF NOT EXISTS public.storage_deletions
(
    id               uuid        PRIMARY KEY DEFAULT uuidv7(),
    object_key       text        NOT NULL CHECK (object_key <> ''),
    is_prefix        boolean     NOT NULL,
    utc_due_date     timestamptz NOT NULL,
    attempt_count    integer     NOT NULL DEFAULT 0,
    created_by_id    uuid        NOT NULL,
    utc_created_date timestamptz NOT NULL,
    updated_by_id    uuid        NULL,
    utc_updated_date timestamptz NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_storage_deletions_object_key_is_prefix
    ON public.storage_deletions (object_key, is_prefix);

CREATE INDEX IF NOT EXISTS ix_storage_deletions_utc_due_date
    ON public.storage_deletions (utc_due_date);

-- Queues the delete of an object (or prefix). Queued again, it keeps the later due date.
CREATE OR REPLACE FUNCTION public.sp_storage_deletions_enqueue(
    p_object_key text,
    p_is_prefix boolean,
    p_utc_due_date timestamptz,
    p_created_by_id uuid,
    p_utc_created_date timestamptz)
RETURNS SETOF public.storage_deletions
LANGUAGE sql
AS $$
    INSERT INTO public.storage_deletions (object_key, is_prefix, utc_due_date, created_by_id, utc_created_date)
    VALUES (p_object_key, p_is_prefix, p_utc_due_date, p_created_by_id, p_utc_created_date)
    ON CONFLICT (object_key, is_prefix) DO UPDATE
        SET utc_due_date     = greatest(public.storage_deletions.utc_due_date, excluded.utc_due_date),
            updated_by_id    = excluded.created_by_id,
            utc_updated_date = excluded.utc_created_date
    RETURNING *;
$$;

CREATE OR REPLACE FUNCTION public.sp_storage_deletions_get_due(p_utc_now timestamptz, p_limit integer)
RETURNS SETOF public.storage_deletions
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.storage_deletions
    WHERE utc_due_date <= p_utc_now
    ORDER BY utc_due_date, id
    LIMIT p_limit;
$$;

-- Removes a done row, unless it was queued again with a later due date meanwhile. Returns rows removed.
CREATE OR REPLACE FUNCTION public.sp_storage_deletions_delete(p_id uuid, p_utc_due_date timestamptz)
RETURNS integer
LANGUAGE sql
AS $$
    WITH deleted AS (
        DELETE FROM public.storage_deletions
        WHERE id = p_id
          AND utc_due_date = p_utc_due_date
        RETURNING 1
    )
    SELECT count(*)::integer
    FROM deleted;
$$;

-- Counts a failed attempt; the row is tried again on the next run.
CREATE OR REPLACE FUNCTION public.sp_storage_deletions_record_failure(
    p_id uuid,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.storage_deletions
LANGUAGE sql
AS $$
    UPDATE public.storage_deletions
    SET attempt_count    = attempt_count + 1,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
    RETURNING *;
$$;

-- ---------------------------------------------------------------------------------------------------------
-- Files.
-- ---------------------------------------------------------------------------------------------------------

-- Bytes of the user's pending uploads whose upload URL may still be in use (touched since p_utc_since),
-- apart from the file with p_exclude_sha256 (the one being asked for again).
CREATE OR REPLACE FUNCTION public.sp_files_get_reserved_bytes(p_user_id uuid, p_utc_since timestamptz, p_exclude_sha256 text)
RETURNS bigint
LANGUAGE sql
STABLE
AS $$
    SELECT coalesce(sum(f.size_bytes), 0)::bigint
    FROM public.files f
    WHERE f.user_id = p_user_id
      AND f.status = 'pending'
      AND coalesce(f.utc_updated_date, f.utc_created_date) >= p_utc_since
      AND f.sha256 <> p_exclude_sha256;
$$;

-- Confirms a pending file of exactly p_size_bytes (the size checked in the bucket) and points it at its
-- final object. Returns no row when it is not pending any more or its declared size changed meanwhile.
CREATE OR REPLACE FUNCTION public.sp_files_confirm(
    p_id uuid,
    p_user_id uuid,
    p_size_bytes bigint,
    p_object_key text,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.files
LANGUAGE sql
AS $$
    UPDATE public.files
    SET status           = 'confirmed',
        object_key       = p_object_key,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND user_id = p_user_id
      AND status = 'pending'
      AND size_bytes = p_size_bytes
    RETURNING *;
$$;

-- The confirmed files of this user out of p_ids.
CREATE OR REPLACE FUNCTION public.sp_files_get_confirmed_by_ids(p_user_id uuid, p_ids uuid[])
RETURNS SETOF public.files
LANGUAGE sql
STABLE
AS $$
    SELECT f.*
    FROM public.files f
    WHERE f.user_id = p_user_id
      AND f.id = ANY (p_ids)
      AND f.status = 'confirmed';
$$;

-- Inside a pack save: locks the confirmed files of this user out of p_ids (in id order, so two saves never
-- deadlock) and marks them as used now. Returns how many there were. A cleanup delete of one of them waits
-- for the save and then sees it as recently used; a file deleted before is missing from the count.
CREATE OR REPLACE FUNCTION public.sp_files_touch_confirmed(
    p_user_id uuid,
    p_ids uuid[],
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS integer
LANGUAGE sql
AS $$
    WITH locked AS (
        SELECT f.id
        FROM public.files f
        WHERE f.user_id = p_user_id
          AND f.id = ANY (p_ids)
          AND f.status = 'confirmed'
        ORDER BY f.id
        FOR UPDATE
    ),
    touched AS (
        UPDATE public.files f
        SET updated_by_id    = p_updated_by_id,
            utc_updated_date = p_utc_updated_date
        FROM locked l
        WHERE f.id = l.id
        RETURNING 1
    )
    SELECT count(*)::integer
    FROM touched;
$$;

-- As in 007, and in the same transaction queues the delete of the file's object.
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

    PERFORM public.sp_storage_deletions_enqueue(v_file.object_key, false, p_utc_updated_date, p_updated_by_id, p_utc_updated_date);

    RETURN NEXT v_file;
END;
$$;

-- ---------------------------------------------------------------------------------------------------------
-- Account deletion.
-- ---------------------------------------------------------------------------------------------------------

-- Deletes the user (packs, stickers and file rows go through ON DELETE CASCADE) and, in the same
-- transaction, queues the delete of every object under p_object_key_prefixes, due at p_utc_due_date.
-- Returns the number of deleted users (0 or 1); nothing is queued when it is 0.
CREATE OR REPLACE FUNCTION public.sp_users_delete(
    p_id uuid,
    p_object_key_prefixes text[],
    p_utc_due_date timestamptz,
    p_created_by_id uuid,
    p_utc_created_date timestamptz)
RETURNS integer
LANGUAGE plpgsql
AS $$
DECLARE
    v_prefix text;
BEGIN
    DELETE FROM public.users
    WHERE id = p_id;

    IF NOT FOUND THEN
        RETURN 0;
    END IF;

    FOREACH v_prefix IN ARRAY p_object_key_prefixes
    LOOP
        PERFORM public.sp_storage_deletions_enqueue(v_prefix, true, p_utc_due_date, p_created_by_id, p_utc_created_date);
    END LOOP;

    RETURN 1;
END;
$$;

DROP FUNCTION IF EXISTS public.sp_users_delete(uuid);

-- Replaced by sp_files_confirm and sp_files_get_confirmed_by_ids.
DROP FUNCTION IF EXISTS public.sp_files_update_status_from_pending(uuid, uuid, text, uuid, timestamptz);
DROP FUNCTION IF EXISTS public.sp_files_get_ids_by_status(uuid, uuid[], text);
