-- Files stored in SeaweedFS (S3 API). This table only holds metadata; the bytes are uploaded by the
-- phone straight to the bucket through a presigned URL, at object_key.
--
-- A file belongs to a user, not to a pack: the same bytes (same sha256) are stored once per user and can
-- be used by several stickers. Packs and stickers point to files by id.
--
-- status: pending   = upload URL handed out, bytes not checked yet, not counted in the quota
--         confirmed = object checked in the bucket and counted in users.used_bytes

CREATE TABLE IF NOT EXISTS public.files
(
    id               uuid        PRIMARY KEY DEFAULT uuidv7(),
    user_id          uuid        NOT NULL REFERENCES public.users (id) ON DELETE CASCADE,
    kind             text        NOT NULL CHECK (kind IN ('source', 'mask', 'layer_image', 'font', 'tray')),
    object_key       text        NOT NULL,
    size_bytes       bigint      NOT NULL CHECK (size_bytes > 0),
    sha256           text        NOT NULL CHECK (sha256 ~ '^[0-9a-f]{64}$'),
    status           text        NOT NULL CHECK (status IN ('pending', 'confirmed')),
    created_by_id    uuid        NOT NULL,
    utc_created_date timestamptz NOT NULL,
    updated_by_id    uuid        NULL,
    utc_updated_date timestamptz NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_files_object_key
    ON public.files (object_key);

-- One row per content per user: uploading the same bytes again reuses the row.
CREATE UNIQUE INDEX IF NOT EXISTS ux_files_user_id_sha256
    ON public.files (user_id, sha256);

-- Packs and stickers may only point to existing files. Ownership and status are checked by PackService.
ALTER TABLE public.packs
    ADD CONSTRAINT fk_packs_tray_file_id FOREIGN KEY (tray_file_id) REFERENCES public.files (id);

ALTER TABLE public.stickers
    ADD CONSTRAINT fk_stickers_source_file_id FOREIGN KEY (source_file_id) REFERENCES public.files (id);

ALTER TABLE public.stickers
    ADD CONSTRAINT fk_stickers_mask_file_id FOREIGN KEY (mask_file_id) REFERENCES public.files (id);
