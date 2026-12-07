-- Source options of a sticker: how the app reads its source, e.g. fps and crop of a GIF or video
-- ({"fps":15,"crop":{"zoom":1,"offsetX":0,"offsetY":0}}). Stored as the app sends it, like effect and layers.
-- See 002_users_stored_procedures.sql for the conventions.

ALTER TABLE public.stickers
    ADD COLUMN IF NOT EXISTS source_options jsonb NULL;

-- Same as in 004, plus source_options. The other sticker functions return s.* and need no change.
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
        trim_start_ms, trim_end_ms, source_options, effect, layers, created_by_id, utc_created_date)
    SELECT x.id, p_pack_id, x.ord, x.emojis, x.keep_background, x.source_kind, x.source_file_id, x.mask_file_id,
           x.trim_start_ms, x.trim_end_ms, x.source_options::jsonb, x.effect::jsonb, x.layers::jsonb, p_created_by_id, p_utc_created_date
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
        source_options text,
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
        source_options   = excluded.source_options,
        effect           = excluded.effect,
        layers           = excluded.layers,
        updated_by_id    = p_updated_by_id,
        utc_updated_date = p_utc_updated_date
    WHERE s.pack_id = p_pack_id
      AND (s.ord, s.emojis, s.keep_background, s.source_kind, s.source_file_id, s.mask_file_id,
           s.trim_start_ms, s.trim_end_ms, s.source_options, s.effect, s.layers)
          IS DISTINCT FROM
          (excluded.ord, excluded.emojis, excluded.keep_background, excluded.source_kind, excluded.source_file_id,
           excluded.mask_file_id, excluded.trim_start_ms, excluded.trim_end_ms, excluded.source_options, excluded.effect, excluded.layers);

    SELECT count(*)::integer
    INTO v_count
    FROM public.stickers s
    WHERE s.pack_id = p_pack_id;

    RETURN v_count;
END;
$$;
