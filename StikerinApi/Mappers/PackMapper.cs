using StikerinApi.Helpers;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Payloads.Packs;
using StikerinApi.Models.Responses.Packs;

namespace StikerinApi.Mappers;

/// <summary>
/// Pure property mapping for packs and stickers. No business logic here.
/// </summary>
public static class PackMapper
{
    public static Pack ToEntity(CreatePackPayload payload)
    {
        Pack pack = new Pack
        {
            Id = payload.Id,
            Name = payload.Name,
            Author = payload.Author,
            IsAnimated = payload.IsAnimated,
            TrayFileId = payload.TrayFileId
        };

        return pack;
    }

    public static Pack ToEntity(Guid id, UpdatePackPayload payload)
    {
        Pack pack = new Pack
        {
            Id = id,
            Name = payload.Name,
            Author = payload.Author,
            IsAnimated = payload.IsAnimated,
            TrayFileId = payload.TrayFileId
        };

        return pack;
    }

    /// <summary>
    /// Effect and Layers are copied as raw JSON text; a missing layers list is left empty for the service to fill.
    /// </summary>
    public static Sticker ToEntity(Guid packId, int order, SaveStickerPayload payload)
    {
        Sticker sticker = new Sticker
        {
            Id = payload.Id,
            PackId = packId,
            Ord = order,
            Emojis = payload.Emojis.ToArray(),
            KeepBackground = payload.KeepBackground,
            SourceKind = payload.SourceKind,
            SourceFileId = payload.SourceFileId,
            MaskFileId = payload.MaskFileId,
            TrimStartMs = payload.TrimStartMs,
            TrimEndMs = payload.TrimEndMs,
            SourceOptions = payload.SourceOptions?.GetRawText(),
            Effect = payload.Effect?.GetRawText(),
            Layers = payload.Layers?.GetRawText() ?? string.Empty
        };

        return sticker;
    }

    public static PackResponse ToResponse(Pack pack, IEnumerable<Sticker> stickers)
    {
        List<StickerResponse> stickerResponses = new List<StickerResponse>();

        foreach (Sticker sticker in stickers)
        {
            stickerResponses.Add(ToResponse(sticker));
        }

        PackResponse response = new PackResponse
        {
            Id = pack.Id,
            Name = pack.Name,
            Author = pack.Author,
            IsAnimated = pack.IsAnimated,
            TrayFileId = pack.TrayFileId,
            Version = pack.Version,
            UtcDeletedDate = pack.UtcDeletedDate,
            Stickers = stickerResponses,
            CreatedById = pack.CreatedById,
            UtcCreatedDate = pack.UtcCreatedDate,
            UpdatedById = pack.UpdatedById,
            UtcUpdatedDate = pack.UtcUpdatedDate
        };

        return response;
    }

    public static StickerResponse ToResponse(Sticker sticker)
    {
        StickerResponse response = new StickerResponse
        {
            Id = sticker.Id,
            Order = sticker.Ord,
            Emojis = sticker.Emojis.ToList(),
            KeepBackground = sticker.KeepBackground,
            SourceKind = sticker.SourceKind,
            SourceFileId = sticker.SourceFileId,
            MaskFileId = sticker.MaskFileId,
            TrimStartMs = sticker.TrimStartMs,
            TrimEndMs = sticker.TrimEndMs,
            SourceOptions = sticker.SourceOptions is null ? null : JsonHelper.ParseElement(sticker.SourceOptions),
            Effect = sticker.Effect is null ? null : JsonHelper.ParseElement(sticker.Effect),
            Layers = JsonHelper.ParseElement(sticker.Layers),
            CreatedById = sticker.CreatedById,
            UtcCreatedDate = sticker.UtcCreatedDate,
            UpdatedById = sticker.UpdatedById,
            UtcUpdatedDate = sticker.UtcUpdatedDate
        };

        return response;
    }
}
