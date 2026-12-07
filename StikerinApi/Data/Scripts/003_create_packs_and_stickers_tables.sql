-- Sticker packs and their stickers: the backup copy of what the phone keeps in Room.
-- Ids are generated on the phone (UUIDv7) so a pack keeps its id across devices.
-- File ids (tray, source, mask) point to rows of public.files, added in a later script.

CREATE TABLE IF NOT EXISTS public.packs
(
    id               uuid        PRIMARY KEY DEFAULT uuidv7(),
    user_id          uuid        NOT NULL REFERENCES public.users (id) ON DELETE CASCADE,
    name             text        NOT NULL,
    author           text        NOT NULL,
    is_animated      boolean     NOT NULL,
    tray_file_id     uuid        NULL,
    version          integer     NOT NULL CHECK (version >= 1),  -- +1 on every change, used to detect conflicts
    utc_deleted_date timestamptz NULL,                           -- soft delete: kept as a tombstone for sync
    created_by_id    uuid        NOT NULL,
    utc_created_date timestamptz NOT NULL,
    updated_by_id    uuid        NULL,
    utc_updated_date timestamptz NULL
);

-- "What changed since my last sync" reads by user and last change time.
CREATE INDEX IF NOT EXISTS ix_packs_user_id_changed
    ON public.packs (user_id, (coalesce(utc_updated_date, utc_created_date)));

CREATE TABLE IF NOT EXISTS public.stickers
(
    id               uuid        PRIMARY KEY DEFAULT uuidv7(),
    pack_id          uuid        NOT NULL REFERENCES public.packs (id) ON DELETE CASCADE,
    ord              integer     NOT NULL,
    emojis           text[]      NOT NULL,
    keep_background  boolean     NOT NULL,
    source_kind      text        NOT NULL CHECK (source_kind IN ('image', 'gif', 'video')),
    source_file_id   uuid        NULL,
    mask_file_id     uuid        NULL,
    trim_start_ms    integer     NULL,
    trim_end_ms      integer     NULL,
    effect           jsonb       NULL,                    -- QualityEffect, null = original quality
    layers           jsonb       NOT NULL DEFAULT '[]',   -- text and image layers, as the app writes them
    created_by_id    uuid        NOT NULL,
    utc_created_date timestamptz NOT NULL,
    updated_by_id    uuid        NULL,
    utc_updated_date timestamptz NULL
);

CREATE INDEX IF NOT EXISTS ix_stickers_pack_id
    ON public.stickers (pack_id, ord);
