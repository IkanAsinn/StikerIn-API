-- Pack and sticker "stored procedures". See 002_users_stored_procedures.sql for the conventions.
-- Every pack function takes p_user_id and filters on it, so a user can never read or change
-- another user's pack, even with a known id.

-- A pack of this user, including a soft-deleted one.
CREATE OR REPLACE FUNCTION public.sp_packs_get_by_id(p_id uuid, p_user_id uuid)
RETURNS SETOF public.packs
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.packs
    WHERE id = p_id
      AND user_id = p_user_id;
$$;

-- p_since NULL: every live pack (first sync / restore).
-- p_since set: every pack changed after it, soft-deleted ones included as tombstones.
CREATE OR REPLACE FUNCTION public.sp_packs_get_changed_since(p_user_id uuid, p_since timestamptz)
RETURNS SETOF public.packs
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.packs
    WHERE user_id = p_user_id
      AND ((p_since IS NULL AND utc_deleted_date IS NULL)
           OR coalesce(utc_updated_date, utc_created_date) > p_since)
    ORDER BY coalesce(utc_updated_date, utc_created_date), id;
$$;

-- Returns no row when the id is already taken (by this user or anyone else).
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
    INSERT INTO public.packs (id, user_id, name, author, is_animated, tray_file_id, version, created_by_id, utc_created_date)
    VALUES (p_id, p_user_id, p_name, p_author, p_is_animated, p_tray_file_id, 1, p_created_by_id, p_utc_created_date)
    ON CONFLICT (id) DO NOTHING
    RETURNING *;
$$;

-- Optimistic concurrency: only updates when the stored version still equals p_version (the version the
-- client edited), and the pack is not deleted. Returns no row otherwise. The version goes up by one.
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
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND user_id = p_user_id
      AND version = p_version
      AND utc_deleted_date IS NULL
    RETURNING *;
$$;

-- Marks the pack deleted (kept as a sync tombstone) and removes its stickers.
-- Returns no row when the pack does not exist or is already deleted.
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

CREATE OR REPLACE FUNCTION public.sp_stickers_get_by_pack_id(p_pack_id uuid)
RETURNS SETOF public.stickers
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.stickers
    WHERE pack_id = p_pack_id
    ORDER BY ord;
$$;

-- The stickers of the live packs that sp_packs_get_changed_since returns for the same arguments.
CREATE OR REPLACE FUNCTION public.sp_stickers_get_changed_since(p_user_id uuid, p_since timestamptz)
RETURNS SETOF public.stickers
LANGUAGE sql
STABLE
AS $$
    SELECT s.*
    FROM public.stickers s
    JOIN public.packs pk ON pk.id = s.pack_id
    WHERE pk.user_id = p_user_id
      AND pk.utc_deleted_date IS NULL
      AND (p_since IS NULL OR coalesce(pk.utc_updated_date, pk.utc_created_date) > p_since)
    ORDER BY s.pack_id, s.ord;
$$;

-- Makes the pack's stickers exactly the ones in p_stickers_json:
--   * stickers of the pack that are not in the list are deleted,
--   * new ids are inserted with the created_* audit values,
--   * existing ids of THIS pack are updated with the updated_* audit values, only when something changed.
-- A sticker id that belongs to another pack is left alone, so the pack ends up with fewer stickers than
-- sent. The function returns the pack's sticker count afterwards; the caller compares it with the number
-- it sent and rolls back on a mismatch.
--
-- p_stickers_json is a JSON array of objects with the snake_case column names (id, ord, emojis, ...).
-- It is typed text rather than jsonb so Dapper can pass it as DbType.String; effect and layers inside it
-- are JSON documents encoded as strings.
CREATE OR REPLACE FUNCTION public.sp_stickers_replace_for_pack(
    p_pack_id uuid,
    p_stickers_json text,
    p_created_by_id uuid,
    p_utc_created_date timestamptz,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS integer
LANGUAGE plpgsql
AS $$
DECLARE
    v_count integer;
BEGIN
    DELETE FROM public.stickers s
    WHERE s.pack_id = p_pack_id
      AND s.id NOT IN (
          SELECT x.id
          FROM jsonb_to_recordset(p_stickers_json::jsonb) AS x(id uuid));

    INSERT INTO public.stickers AS s (
        id, pack_id, ord, emojis, keep_background, source_kind, source_file_id, mask_file_id,
        trim_start_ms, trim_end_ms, effect, layers, created_by_id, utc_created_date)
    SELECT x.id, p_pack_id, x.ord, x.emojis, x.keep_background, x.source_kind, x.source_file_id, x.mask_file_id,
           x.trim_start_ms, x.trim_end_ms, x.effect::jsonb, x.layers::jsonb, p_created_by_id, p_utc_created_date
    FROM jsonb_to_recordset(p_stickers_json::jsonb) AS x(
        id uuid,
        ord integer,
        emojis text[],
        keep_background boolean,
        source_kind text,
        source_file_id uuid,
        mask_file_id uuid,
        trim_start_ms integer,
        trim_end_ms integer,
        effect text,
        layers text)
    ON CONFLICT (id) DO UPDATE
    SET ord              = excluded.ord,
        emojis           = excluded.emojis,
        keep_background  = excluded.keep_background,
        source_kind      = excluded.source_kind,
        source_file_id   = excluded.source_file_id,
        mask_file_id     = excluded.mask_file_id,
        trim_start_ms    = excluded.trim_start_ms,
        trim_end_ms      = excluded.trim_end_ms,
        effect           = excluded.effect,
        layers           = excluded.layers,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE s.pack_id = p_pack_id
      AND (s.ord, s.emojis, s.keep_background, s.source_kind, s.source_file_id, s.mask_file_id,
           s.trim_start_ms, s.trim_end_ms, s.effect, s.layers)
          IS DISTINCT FROM
          (excluded.ord, excluded.emojis, excluded.keep_background, excluded.source_kind, excluded.source_file_id,
           excluded.mask_file_id, excluded.trim_start_ms, excluded.trim_end_ms, excluded.effect, excluded.layers);

    SELECT count(*)::integer
    INTO v_count
    FROM public.stickers s
    WHERE s.pack_id = p_pack_id;

    RETURN v_count;
END;
$$;
