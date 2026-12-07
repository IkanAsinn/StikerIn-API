-- User "stored procedures".
-- PostgreSQL procedures cannot return result sets, so these are FUNCTIONS. The API calls them with
-- Dapper using CommandType.StoredProcedure; Npgsql's stored procedure compatibility mode
-- (enabled in Program.cs) turns that into: SELECT * FROM function("p_name" := $1, ...).
--
-- Rules:
--   * Function names must match Models/Constants/StoredProcedures.cs
--   * Parameter names are the snake_case column name prefixed with "p_" (p_id, p_utc_created_date).
--     The prefix prevents parameters from clashing with column names. They must match the names
--     passed to DynamicParameters in the repository.
--   * Create sets created_by_id/utc_created_date; update sets updated_by_id/utc_updated_date and
--     never changes created_by_id/utc_created_date.
--   * No business logic here, only data access.

CREATE OR REPLACE FUNCTION public.sp_users_get_by_subject(p_subject text)
RETURNS SETOF public.users
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.users
    WHERE subject = p_subject;
$$;

-- Inserts the user unless a row with the same subject already exists, then returns that subject's row.
-- Two first requests from the same user can arrive at the same time; both get the same row.
CREATE OR REPLACE FUNCTION public.sp_users_create_if_missing(
    p_id uuid,
    p_subject text,
    p_quota_bytes bigint,
    p_created_by_id uuid,
    p_utc_created_date timestamptz)
RETURNS SETOF public.users
LANGUAGE plpgsql
AS $$
BEGIN
    INSERT INTO public.users (id, subject, quota_bytes, used_bytes, created_by_id, utc_created_date)
    VALUES (p_id, p_subject, p_quota_bytes, 0, p_created_by_id, p_utc_created_date)
    ON CONFLICT (subject) DO NOTHING;

    RETURN QUERY
        SELECT *
        FROM public.users u
        WHERE u.subject = p_subject;
END;
$$;
