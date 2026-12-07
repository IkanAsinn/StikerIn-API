-- Application tables (accessed through Dapper + stored procedures).
-- Identity tables are created separately by EF Core migrations in the "identity" schema.
--
-- Requires PostgreSQL 18+ (built-in uuidv7()).
-- Every uuid primary key is UUIDv7: the app sets Guid.CreateVersion7() and the column defaults to uuidv7().
--
-- Every table includes the audit columns:
--   created_by_id uuid NOT NULL, utc_created_date timestamptz NOT NULL,
--   updated_by_id uuid NULL,     utc_updated_date timestamptz NULL

CREATE TABLE IF NOT EXISTS public.products
(
    id               uuid           PRIMARY KEY DEFAULT uuidv7(),
    name             text           NOT NULL,
    description      text           NULL,
    price            numeric(18, 2) NOT NULL CHECK (price > 0),
    created_by_id    uuid           NOT NULL,
    utc_created_date timestamptz    NOT NULL,
    updated_by_id    uuid           NULL,
    utc_updated_date timestamptz    NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_products_name_lower
    ON public.products (lower(name));
