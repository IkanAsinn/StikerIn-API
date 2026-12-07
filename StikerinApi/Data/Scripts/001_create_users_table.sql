-- Application tables (accessed through Dapper + stored procedures).
--
-- Requires PostgreSQL 18+ (built-in uuidv7()).
-- Every uuid primary key is UUIDv7: the app sets Guid.CreateVersion7() and the column defaults to uuidv7().
--
-- Every table includes the audit columns:
--   created_by_id uuid NOT NULL, utc_created_date timestamptz NOT NULL,
--   updated_by_id uuid NULL,     utc_updated_date timestamptz NULL

-- Local users. Sign-in is handled by Authentik; this table only links the token's "sub" claim
-- to a local id and holds the backup storage quota. A row is created on the user's first request.
CREATE TABLE IF NOT EXISTS public.users
(
    id               uuid        PRIMARY KEY DEFAULT uuidv7(),
    subject          text        NOT NULL,
    quota_bytes      bigint      NOT NULL CHECK (quota_bytes >= 0),
    used_bytes       bigint      NOT NULL DEFAULT 0 CHECK (used_bytes >= 0),
    created_by_id    uuid        NOT NULL,
    utc_created_date timestamptz NOT NULL,
    updated_by_id    uuid        NULL,
    utc_updated_date timestamptz NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_users_subject
    ON public.users (subject);
