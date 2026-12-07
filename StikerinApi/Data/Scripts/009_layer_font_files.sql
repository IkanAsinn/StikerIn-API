-- Text layers can use an imported font that is backed up as a file (kind "font"); the layer points to it
-- with fontFileId. Such a file counts as referenced, so the cleanup job keeps it.
-- See 002_users_stored_procedures.sql for the conventions.

-- True when a pack or sticker of the user still points to the file: as tray, source or mask, or as
-- fileId / maskFileId / fontFileId of a layer object. Layer ids are compared lowercase because the app writes them.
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
                   OR lower(layer ->> 'maskFileId') = p_file_id::text
                   OR lower(layer ->> 'fontFileId') = p_file_id::text));
$$;
