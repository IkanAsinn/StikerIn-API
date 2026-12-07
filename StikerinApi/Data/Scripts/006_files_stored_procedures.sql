-- File and quota "stored procedures". See 002_users_stored_procedures.sql for the conventions.
-- Every file function takes p_user_id and filters on it.

CREATE OR REPLACE FUNCTION public.sp_users_get_by_id(p_id uuid)
RETURNS SETOF public.users
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.users
    WHERE id = p_id;
$$;

-- Adds p_used_bytes (negative to free space) to the user's used_bytes, only while the result stays
-- between 0 and quota_bytes. Returns no row when it would not.
CREATE OR REPLACE FUNCTION public.sp_users_add_used_bytes(
    p_id uuid,
    p_used_bytes bigint,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.users
LANGUAGE sql
AS $$
    UPDATE public.users
    SET used_bytes       = used_bytes + p_used_bytes,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND used_bytes + p_used_bytes BETWEEN 0 AND quota_bytes
    RETURNING *;
$$;

CREATE OR REPLACE FUNCTION public.sp_files_get_by_id(p_id uuid, p_user_id uuid)
RETURNS SETOF public.files
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.files
    WHERE id = p_id
      AND user_id = p_user_id;
$$;

CREATE OR REPLACE FUNCTION public.sp_files_get_by_sha256(p_user_id uuid, p_sha256 text)
RETURNS SETOF public.files
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.files
    WHERE user_id = p_user_id
      AND sha256 = p_sha256;
$$;

-- Inserts the file unless this user already has one with the same sha256, then returns that user's
-- row for the sha256 (the new one, or the one that won a race).
CREATE OR REPLACE FUNCTION public.sp_files_create_if_missing(
    p_id uuid,
    p_user_id uuid,
    p_kind text,
    p_object_key text,
    p_size_bytes bigint,
    p_sha256 text,
    p_status text,
    p_created_by_id uuid,
    p_utc_created_date timestamptz)
RETURNS SETOF public.files
LANGUAGE plpgsql
AS $$
BEGIN
    INSERT INTO public.files (id, user_id, kind, object_key, size_bytes, sha256, status, created_by_id, utc_created_date)
    VALUES (p_id, p_user_id, p_kind, p_object_key, p_size_bytes, p_sha256, p_status, p_created_by_id, p_utc_created_date)
    ON CONFLICT (user_id, sha256) DO NOTHING;

    RETURN QUERY
        SELECT *
        FROM public.files f
        WHERE f.user_id = p_user_id
          AND f.sha256 = p_sha256;
END;
$$;

-- Lets a new upload attempt of a pending file declare its kind and size again.
-- Returns no row when the file is not pending (any more).
CREATE OR REPLACE FUNCTION public.sp_files_update_pending(
    p_id uuid,
    p_user_id uuid,
    p_kind text,
    p_size_bytes bigint,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.files
LANGUAGE sql
AS $$
    UPDATE public.files
    SET kind             = p_kind,
        size_bytes       = p_size_bytes,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND user_id = p_user_id
      AND status = 'pending'
    RETURNING *;
$$;

-- Moves a pending file to p_status. Returns no row when it was not pending (e.g. already confirmed).
CREATE OR REPLACE FUNCTION public.sp_files_update_status_from_pending(
    p_id uuid,
    p_user_id uuid,
    p_status text,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.files
LANGUAGE sql
AS $$
    UPDATE public.files
    SET status           = p_status,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
      AND user_id = p_user_id
      AND status = 'pending'
    RETURNING *;
$$;

-- The ids, out of p_ids, of this user's files that have p_status.
CREATE OR REPLACE FUNCTION public.sp_files_get_ids_by_status(p_user_id uuid, p_ids uuid[], p_status text)
RETURNS TABLE (id uuid)
LANGUAGE sql
STABLE
AS $$
    SELECT f.id
    FROM public.files f
    WHERE f.user_id = p_user_id
      AND f.id = ANY (p_ids)
      AND f.status = p_status;
$$;
