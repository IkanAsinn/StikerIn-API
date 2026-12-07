-- Product "stored procedures".
-- PostgreSQL procedures cannot return result sets, so these are FUNCTIONS. The API calls them with
-- Dapper using CommandType.StoredProcedure; Npgsql's stored procedure compatibility mode
-- (enabled in Program.cs) turns that into: SELECT * FROM function("p_name" := $1, ...).
--
-- Rules:
--   * Function names must match Models/Constants/StoredProcedures.cs
--   * Parameter names are the snake_case column name prefixed with "p_" (p_id, p_utc_created_date),
--     the PostgreSQL equivalent of SQL Server's "@". The prefix prevents parameters from
--     clashing with column names. They must match the names passed to DynamicParameters
--     in the repository.
--   * Create sets created_by_id/utc_created_date; update sets updated_by_id/utc_updated_date and
--     never changes created_by_id/utc_created_date.
--   * No business logic here, only data access.

CREATE OR REPLACE FUNCTION public.sp_products_get_all()
RETURNS SETOF public.products
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.products
    ORDER BY utc_created_date DESC;
$$;

CREATE OR REPLACE FUNCTION public.sp_products_get_by_id(p_id uuid)
RETURNS SETOF public.products
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.products
    WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION public.sp_products_get_by_name(p_name text)
RETURNS SETOF public.products
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM public.products
    WHERE lower(name) = lower(p_name);
$$;

CREATE OR REPLACE FUNCTION public.sp_products_create(
    p_id uuid,
    p_name text,
    p_description text,
    p_price numeric,
    p_created_by_id uuid,
    p_utc_created_date timestamptz)
RETURNS SETOF public.products
LANGUAGE sql
AS $$
    INSERT INTO public.products (id, name, description, price, created_by_id, utc_created_date)
    VALUES (p_id, p_name, p_description, p_price, p_created_by_id, p_utc_created_date)
    RETURNING *;
$$;

CREATE OR REPLACE FUNCTION public.sp_products_update(
    p_id uuid,
    p_name text,
    p_description text,
    p_price numeric,
    p_updated_by_id uuid,
    p_utc_updated_date timestamptz)
RETURNS SETOF public.products
LANGUAGE sql
AS $$
    UPDATE public.products
    SET name             = p_name,
        description      = p_description,
        price            = p_price,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE id = p_id
    RETURNING *;
$$;

CREATE OR REPLACE FUNCTION public.sp_products_delete(p_id uuid)
RETURNS integer
LANGUAGE sql
AS $$
    WITH deleted AS (
        DELETE FROM public.products
        WHERE id = p_id
        RETURNING 1
    )
    SELECT count(*)::integer
    FROM deleted;
$$;
