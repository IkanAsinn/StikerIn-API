using System.Text.Json;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Mappers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Options;
using StikerinApi.Models.Payloads.Packs;
using StikerinApi.Models.Responses.Packs;
using Microsoft.Extensions.Options;

namespace StikerinApi.Services;

/// <summary>
/// Pack backup and sync rules: payload checks WhatsApp needs, optimistic concurrency on the pack version,
/// soft delete and the sync cursor.
/// </summary>
public class PackService : IPackService
{
    private const int UuidV7Version = 7;

    private readonly IPackRepository _packRepository;
    private readonly IFileRepository _fileRepository;
    private readonly SyncOptions _syncOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PackService> _logger;

    public PackService(
        IPackRepository packRepository,
        IFileRepository fileRepository,
        IOptions<SyncOptions> syncOptions,
        TimeProvider timeProvider,
        ILogger<PackService> logger)
    {
        _packRepository = packRepository;
        _fileRepository = fileRepository;
        _syncOptions = syncOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<PackChangesResponse> GetChangesAsync(DateTimeOffset? since, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        // Taken before reading, and moved back by the overlap, so a change saved while we read is sent again
        // next time instead of being skipped.
        DateTime nextSince = _timeProvider.GetUtcNow().UtcDateTime.AddSeconds(-_syncOptions.CursorOverlapSeconds);
        DateTime? utcSince = since?.UtcDateTime;

        IReadOnlyList<Pack> packs = await _packRepository.GetChangedSinceAsync(currentUserId, utcSince, cancellationToken);
        IReadOnlyList<Sticker> stickers = await _packRepository.GetStickersChangedSinceAsync(currentUserId, utcSince, cancellationToken);

        ILookup<Guid, Sticker> stickersByPackId = stickers.ToLookup(sticker => sticker.PackId);
        List<PackResponse> packResponses = new List<PackResponse>();

        foreach (Pack pack in packs)
        {
            packResponses.Add(PackMapper.ToResponse(pack, stickersByPackId[pack.Id]));
        }

        PackChangesResponse response = new PackChangesResponse
        {
            Packs = packResponses,
            NextSince = nextSince
        };

        methodLog.LogCount(nameof(packs), packs);
        methodLog.LogSuccess();

        return response;
    }

    public async Task<PackResponse> GetByIdAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        Pack? pack = await _packRepository.GetByIdAsync(id, currentUserId, cancellationToken);

        if (pack is null || pack.UtcDeletedDate is not null)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Packs.NotFound, id));
        }

        IReadOnlyList<Sticker> stickers = await _packRepository.GetStickersByPackIdAsync(id, cancellationToken);

        methodLog.LogSuccess();

        return PackMapper.ToResponse(pack, stickers);
    }

    public async Task<PackResponse> CreateAsync(CreatePackPayload payload, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(payload.Id), payload.Id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        Pack pack = PackMapper.ToEntity(payload);
        pack.UserId = currentUserId;
        pack.Name = pack.Name.Trim();
        pack.Author = pack.Author.Trim();
        pack.Version = 1;
        pack.CreatedById = currentUserId;
        pack.UtcCreatedDate = _timeProvider.GetUtcNow().UtcDateTime;

        List<Sticker> stickers = BuildStickers(pack.Id, pack.IsAnimated, payload.Stickers);

        await EnsureFilesAreConfirmedAsync(pack, stickers, currentUserId, cancellationToken);

        Pack? createdPack = await _packRepository.CreateWithStickersAsync(pack, stickers, cancellationToken);

        if (createdPack is null)
        {
            Pack? existingPack = await _packRepository.GetByIdAsync(pack.Id, currentUserId, cancellationToken);

            if (existingPack is not null)
            {
                throw new ConflictException(string.Format(ErrorMessages.Packs.AlreadyExists, pack.Id));
            }

            throw new ConflictException(ErrorMessages.Packs.IdsInUse);
        }

        IReadOnlyList<Sticker> savedStickers = await _packRepository.GetStickersByPackIdAsync(createdPack.Id, cancellationToken);

        _logger.LogInformation("Pack {PackId} created with {StickerCount} stickers", createdPack.Id, savedStickers.Count);
        methodLog.LogSuccess();

        return PackMapper.ToResponse(createdPack, savedStickers);
    }

    public async Task<PackResponse> UpdateAsync(Guid id, UpdatePackPayload payload, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        // [Required] on the payload guarantees a value here.
        int baseVersion = payload.BaseVersion!.Value;
        methodLog.LogParameter(nameof(baseVersion), baseVersion);

        Pack pack = PackMapper.ToEntity(id, payload);
        pack.UserId = currentUserId;
        pack.Name = pack.Name.Trim();
        pack.Author = pack.Author.Trim();
        pack.UpdatedById = currentUserId;
        pack.UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime;

        List<Sticker> stickers = BuildStickers(pack.Id, pack.IsAnimated, payload.Stickers);

        await EnsureFilesAreConfirmedAsync(pack, stickers, currentUserId, cancellationToken);

        Pack? updatedPack = await _packRepository.UpdateWithStickersAsync(pack, baseVersion, stickers, cancellationToken);

        if (updatedPack is null)
        {
            throw await GetUpdateRefusedExceptionAsync(id, baseVersion, currentUserId, cancellationToken);
        }

        IReadOnlyList<Sticker> savedStickers = await _packRepository.GetStickersByPackIdAsync(id, cancellationToken);

        _logger.LogInformation("Pack {PackId} updated to version {Version}", id, updatedPack.Version);
        methodLog.LogSuccess();

        return PackMapper.ToResponse(updatedPack, savedStickers);
    }

    public async Task<PackResponse> DeleteAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        Pack pack = new Pack
        {
            Id = id,
            UserId = currentUserId,
            UpdatedById = currentUserId,
            UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime
        };

        Pack? deletedPack = await _packRepository.SoftDeleteAsync(pack, cancellationToken);

        if (deletedPack is not null)
        {
            _logger.LogInformation("Pack {PackId} deleted", id);
            methodLog.LogSuccess();

            return PackMapper.ToResponse(deletedPack, new List<Sticker>());
        }

        Pack? existingPack = await _packRepository.GetByIdAsync(id, currentUserId, cancellationToken);

        if (existingPack is null)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Packs.NotFound, id));
        }

        // Already deleted (e.g. a retried request): deleting again succeeds without changing anything.
        methodLog.LogSuccess();

        return PackMapper.ToResponse(existingPack, new List<Sticker>());
    }

    /// <summary>
    /// Every file the pack points to (tray, sources, masks and the files inside image layers) must be a
    /// confirmed file of this user, so a restore can always download it.
    /// </summary>
    private async Task EnsureFilesAreConfirmedAsync(Pack pack, IReadOnlyList<Sticker> stickers, Guid currentUserId, CancellationToken cancellationToken)
    {
        HashSet<Guid> referencedFileIds = CollectFileIds(pack, stickers);

        if (referencedFileIds.Count == 0)
        {
            return;
        }

        IReadOnlyList<Guid> confirmedFileIds = await _fileRepository.GetIdsByStatusAsync(
            currentUserId,
            referencedFileIds,
            FileStatuses.Confirmed,
            cancellationToken);

        referencedFileIds.ExceptWith(confirmedFileIds);

        if (referencedFileIds.Count == 0)
        {
            return;
        }

        List<string> errors = new List<string>();

        foreach (Guid missingFileId in referencedFileIds)
        {
            errors.Add(string.Format(ValidationMessages.Packs.FileNotAvailable, missingFileId));
        }

        throw new BadRequestException(ErrorMessages.ValidationFailed, errors);
    }

    private static HashSet<Guid> CollectFileIds(Pack pack, IReadOnlyList<Sticker> stickers)
    {
        HashSet<Guid> fileIds = new HashSet<Guid>();

        AddIfPresent(fileIds, pack.TrayFileId);

        foreach (Sticker sticker in stickers)
        {
            AddIfPresent(fileIds, sticker.SourceFileId);
            AddIfPresent(fileIds, sticker.MaskFileId);
            AddLayerFileIds(fileIds, sticker.Layers);
        }

        return fileIds;
    }

    /// <summary>
    /// Reads fileId, maskFileId and fontFileId (UUID strings) of every layer object. Other layer content is not inspected.
    /// </summary>
    private static void AddLayerFileIds(HashSet<Guid> fileIds, string layersJson)
    {
        using JsonDocument layers = JsonDocument.Parse(layersJson);

        foreach (JsonElement layer in layers.RootElement.EnumerateArray())
        {
            if (layer.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (string propertyName in LayerJsonProperties.FileIdProperties)
            {
                bool hasStringValue = layer.TryGetProperty(propertyName, out JsonElement fileIdElement)
                    && fileIdElement.ValueKind == JsonValueKind.String;

                if (hasStringValue && fileIdElement.TryGetGuid(out Guid fileId))
                {
                    fileIds.Add(fileId);
                }
            }
        }
    }

    private static void AddIfPresent(HashSet<Guid> fileIds, Guid? fileId)
    {
        if (fileId is not null)
        {
            fileIds.Add(fileId.Value);
        }
    }

    /// <summary>
    /// The update matched no row, or a sticker id belongs to another pack. Works out which.
    /// </summary>
    private async Task<AppException> GetUpdateRefusedExceptionAsync(Guid id, int baseVersion, Guid currentUserId, CancellationToken cancellationToken)
    {
        Pack? existingPack = await _packRepository.GetByIdAsync(id, currentUserId, cancellationToken);

        if (existingPack is null)
        {
            return new NotFoundException(string.Format(ErrorMessages.Packs.NotFound, id));
        }

        if (existingPack.UtcDeletedDate is not null)
        {
            return new ConflictException(string.Format(ErrorMessages.Packs.Deleted, id));
        }

        if (existingPack.Version != baseVersion)
        {
            return new ConflictException(string.Format(ErrorMessages.Packs.VersionConflict, id, baseVersion, existingPack.Version));
        }

        return new ConflictException(ErrorMessages.Packs.IdsInUse);
    }

    /// <summary>
    /// Validates the sticker list against the rules WhatsApp and the sync need, and maps it to entities.
    /// The position in the list becomes the sticker order. Throws BadRequestException with every problem found.
    /// </summary>
    private static List<Sticker> BuildStickers(Guid packId, bool isAnimated, IReadOnlyList<SaveStickerPayload> stickerPayloads)
    {
        List<string> errors = new List<string>();

        if (packId.Version != UuidV7Version)
        {
            errors.Add(ValidationMessages.Packs.IdNotUuidV7);
        }

        HashSet<Guid> seenStickerIds = new HashSet<Guid>();
        List<Sticker> stickers = new List<Sticker>();

        for (int index = 0; index < stickerPayloads.Count; index++)
        {
            SaveStickerPayload stickerPayload = stickerPayloads[index];

            ValidateSticker(index, isAnimated, stickerPayload, seenStickerIds, errors);

            Sticker sticker = PackMapper.ToEntity(packId, index, stickerPayload);

            if (sticker.Layers.Length == 0)
            {
                sticker.Layers = JsonValues.EmptyArray;
            }

            stickers.Add(sticker);
        }

        if (errors.Count > 0)
        {
            throw new BadRequestException(ErrorMessages.ValidationFailed, errors);
        }

        return stickers;
    }

    private static void ValidateSticker(
        int index,
        bool isAnimated,
        SaveStickerPayload sticker,
        HashSet<Guid> seenStickerIds,
        List<string> errors)
    {
        if (sticker.Id.Version != UuidV7Version)
        {
            errors.Add(string.Format(ValidationMessages.Packs.StickerIdNotUuidV7, index));
        }

        if (!seenStickerIds.Add(sticker.Id))
        {
            errors.Add(string.Format(ValidationMessages.Packs.StickerIdDuplicated, index, sticker.Id));
        }

        foreach (string emoji in sticker.Emojis)
        {
            bool isEmojiValid = !string.IsNullOrWhiteSpace(emoji) && emoji.Length <= ValidationLimits.EmojiMaxLength;

            if (!isEmojiValid)
            {
                errors.Add(string.Format(ValidationMessages.Packs.EmojiInvalid, index, ValidationLimits.EmojiMaxLength));
                break;
            }
        }

        ValidateSource(index, isAnimated, sticker, errors);
        ValidateJson(index, sticker, errors);
    }

    private static void ValidateSource(int index, bool isAnimated, SaveStickerPayload sticker, List<string> errors)
    {
        if (!StickerSourceKinds.All.Contains(sticker.SourceKind))
        {
            errors.Add(string.Format(ValidationMessages.Packs.SourceKindInvalid, index));
            return;
        }

        bool isAnimatedSource = sticker.SourceKind != StickerSourceKinds.Image;

        if (isAnimatedSource != isAnimated)
        {
            errors.Add(string.Format(ValidationMessages.Packs.SourceKindMismatch, index));
        }

        bool hasTrim = sticker.TrimStartMs is not null || sticker.TrimEndMs is not null;

        if (!isAnimatedSource)
        {
            if (hasTrim)
            {
                errors.Add(string.Format(ValidationMessages.Packs.TrimNotAllowed, index));
            }

            return;
        }

        if (sticker.TrimStartMs is null || sticker.TrimEndMs is null)
        {
            errors.Add(string.Format(ValidationMessages.Packs.TrimRequired, index));
            return;
        }

        if (sticker.TrimEndMs <= sticker.TrimStartMs)
        {
            errors.Add(string.Format(ValidationMessages.Packs.TrimInvalid, index));
        }
    }

    /// <summary>
    /// Every layer is an object whose id is a UUIDv7, unique within the sticker.
    /// </summary>
    private static void ValidateLayerIds(int stickerIndex, JsonElement layers, List<string> errors)
    {
        HashSet<Guid> seenLayerIds = new HashSet<Guid>();
        int layerIndex = 0;

        foreach (JsonElement layer in layers.EnumerateArray())
        {
            if (layer.ValueKind != JsonValueKind.Object)
            {
                errors.Add(string.Format(ValidationMessages.Packs.LayerNotObject, stickerIndex, layerIndex));
                layerIndex++;
                continue;
            }

            bool hasStringId = layer.TryGetProperty(LayerJsonProperties.Id, out JsonElement idElement)
                && idElement.ValueKind == JsonValueKind.String;
            Guid layerId = Guid.Empty;
            bool isUuidV7 = hasStringId
                && idElement.TryGetGuid(out layerId)
                && layerId.Version == UuidV7Version;

            if (!isUuidV7)
            {
                errors.Add(string.Format(ValidationMessages.Packs.LayerIdNotUuidV7, stickerIndex, layerIndex));
            }
            else if (!seenLayerIds.Add(layerId))
            {
                errors.Add(string.Format(ValidationMessages.Packs.LayerIdDuplicated, stickerIndex, layerIndex, layerId));
            }

            layerIndex++;
        }
    }

    private static void ValidateJson(int index, SaveStickerPayload sticker, List<string> errors)
    {
        if (sticker.Layers is JsonElement layers)
        {
            if (layers.ValueKind != JsonValueKind.Array)
            {
                errors.Add(string.Format(ValidationMessages.Packs.LayersNotArray, index));
            }
            else if (layers.GetRawText().Length > ValidationLimits.LayersMaxJsonLength)
            {
                errors.Add(string.Format(ValidationMessages.Packs.LayersTooLarge, index, ValidationLimits.LayersMaxJsonLength));
            }
            else
            {
                ValidateLayerIds(index, layers, errors);
            }
        }

        if (sticker.SourceOptions is JsonElement sourceOptions && sourceOptions.ValueKind != JsonValueKind.Null)
        {
            if (sourceOptions.ValueKind != JsonValueKind.Object)
            {
                errors.Add(string.Format(ValidationMessages.Packs.SourceOptionsNotObject, index));
            }
            else if (sourceOptions.GetRawText().Length > ValidationLimits.SourceOptionsMaxJsonLength)
            {
                errors.Add(string.Format(ValidationMessages.Packs.SourceOptionsTooLarge, index, ValidationLimits.SourceOptionsMaxJsonLength));
            }
        }

        if (sticker.Effect is JsonElement effect && effect.ValueKind != JsonValueKind.Null)
        {
            if (effect.ValueKind != JsonValueKind.Object)
            {
                errors.Add(string.Format(ValidationMessages.Packs.EffectNotObject, index));
            }
            else if (effect.GetRawText().Length > ValidationLimits.EffectMaxJsonLength)
            {
                errors.Add(string.Format(ValidationMessages.Packs.EffectTooLarge, index, ValidationLimits.EffectMaxJsonLength));
            }
        }
    }
}
