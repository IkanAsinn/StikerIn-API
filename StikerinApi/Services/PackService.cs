using System.Globalization;
using System.Text.Json;
using StikerinApi.Extensions;
using StikerinApi.Helpers;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Mappers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Payloads.Packs;
using StikerinApi.Models.Responses.Packs;

namespace StikerinApi.Services;

/// <summary>
/// Pack backup and sync rules: payload checks WhatsApp needs, optimistic concurrency on the pack version,
/// soft delete and the sync cursor.
///
/// The sync cursor is the user's change number (Pack.ChangeSeq) as a string. The user's changes commit in
/// the order of their numbers, so a cursor never skips a change. A cursor that is not a number (e.g. one
/// from an older API version) starts the sync over from scratch.
/// </summary>
public class PackService : IPackService
{
    private const int UuidV7Version = 7;

    private readonly IPackRepository _packRepository;
    private readonly IFileRepository _fileRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PackService> _logger;

    public PackService(
        IPackRepository packRepository,
        IFileRepository fileRepository,
        TimeProvider timeProvider,
        ILogger<PackService> logger)
    {
        _packRepository = packRepository;
        _fileRepository = fileRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<PackChangesResponse> GetChangesAsync(string? since, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        long? sinceChangeSeq = ParseCursor(since);
        bool isFullSync = sinceChangeSeq is null;
        methodLog.LogParameter(nameof(isFullSync), isFullSync);

        (IReadOnlyList<Pack> packs, IReadOnlyList<Sticker> stickers) = await _packRepository.GetChangesAsync(currentUserId, sinceChangeSeq, cancellationToken);

        ILookup<Guid, Sticker> stickersByPackId = stickers.ToLookup(sticker => sticker.PackId);
        List<PackResponse> packResponses = new List<PackResponse>();
        long nextChangeSeq = sinceChangeSeq ?? 0;

        foreach (Pack pack in packs)
        {
            packResponses.Add(PackMapper.ToResponse(pack, stickersByPackId[pack.Id]));
            nextChangeSeq = Math.Max(nextChangeSeq, pack.ChangeSeq);
        }

        PackChangesResponse response = new PackChangesResponse
        {
            Packs = packResponses,
            NextSince = nextChangeSeq.ToString(CultureInfo.InvariantCulture)
        };

        methodLog.LogCount(nameof(packs), packs);
        methodLog.LogParameter(nameof(nextChangeSeq), nextChangeSeq);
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

        HashSet<Guid> fileIds = await EnsureFilesAreUsableAsync(pack, stickers, currentUserId, cancellationToken);

        Pack? createdPack = await _packRepository.CreateWithStickersAsync(pack, stickers, fileIds, cancellationToken);

        if (createdPack is null)
        {
            // A file may have been removed by the cleanup job after the check above.
            await EnsureFilesAreUsableAsync(pack, stickers, currentUserId, cancellationToken);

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

        HashSet<Guid> fileIds = await EnsureFilesAreUsableAsync(pack, stickers, currentUserId, cancellationToken);

        Pack? updatedPack = await _packRepository.UpdateWithStickersAsync(pack, baseVersion, stickers, fileIds, cancellationToken);

        if (updatedPack is null)
        {
            // A file may have been removed by the cleanup job after the check above.
            await EnsureFilesAreUsableAsync(pack, stickers, currentUserId, cancellationToken);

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
    /// Every file the pack points to (tray, sources, masks and the files inside layers) must be a confirmed
    /// file of this user, so a restore can always download it, and fit the size limit of where it is used.
    /// Returns the ids of those files.
    /// </summary>
    private async Task<HashSet<Guid>> EnsureFilesAreUsableAsync(Pack pack, IReadOnlyList<Sticker> stickers, Guid currentUserId, CancellationToken cancellationToken)
    {
        Dictionary<Guid, long> maxBytesByFileId = CollectFileLimits(pack, stickers);
        HashSet<Guid> fileIds = new HashSet<Guid>(maxBytesByFileId.Keys);

        if (fileIds.Count == 0)
        {
            return fileIds;
        }

        IReadOnlyList<StoredFile> confirmedFiles = await _fileRepository.GetConfirmedByIdsAsync(currentUserId, fileIds, cancellationToken);

        List<string> errors = new List<string>();
        HashSet<Guid> missingFileIds = new HashSet<Guid>(fileIds);

        foreach (StoredFile confirmedFile in confirmedFiles)
        {
            missingFileIds.Remove(confirmedFile.Id);

            long maxBytes = maxBytesByFileId[confirmedFile.Id];

            if (confirmedFile.SizeBytes > maxBytes)
            {
                errors.Add(string.Format(ValidationMessages.Packs.FileTooLargeForUse, confirmedFile.Id, confirmedFile.SizeBytes, maxBytes));
            }
        }

        foreach (Guid missingFileId in missingFileIds)
        {
            errors.Add(string.Format(ValidationMessages.Packs.FileNotAvailable, missingFileId));
        }

        if (errors.Count > 0)
        {
            throw new BadRequestException(ErrorMessages.ValidationFailed, errors);
        }

        return fileIds;
    }

    /// <summary>
    /// Every file id the pack uses, with the strictest size limit of the places it is used in.
    /// </summary>
    private static Dictionary<Guid, long> CollectFileLimits(Pack pack, IReadOnlyList<Sticker> stickers)
    {
        Dictionary<Guid, long> maxBytesByFileId = new Dictionary<Guid, long>();

        AddFileLimit(maxBytesByFileId, pack.TrayFileId, FileKinds.Tray);

        foreach (Sticker sticker in stickers)
        {
            AddFileLimit(maxBytesByFileId, sticker.SourceFileId, FileKinds.Source);
            AddFileLimit(maxBytesByFileId, sticker.MaskFileId, FileKinds.Mask);
            AddLayerFileLimits(maxBytesByFileId, sticker.Layers);
        }

        return maxBytesByFileId;
    }

    /// <summary>
    /// Reads fileId, maskFileId and fontFileId (UUID strings) of every layer object. Other layer content is not inspected.
    /// </summary>
    private static void AddLayerFileLimits(Dictionary<Guid, long> maxBytesByFileId, string layersJson)
    {
        using JsonDocument layers = JsonDocument.Parse(layersJson);

        foreach (JsonElement layer in layers.RootElement.EnumerateArray())
        {
            if (layer.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (KeyValuePair<string, string> property in LayerJsonProperties.FileKindsByFileIdProperty)
            {
                bool hasStringValue = layer.TryGetProperty(property.Key, out JsonElement fileIdElement)
                    && fileIdElement.ValueKind == JsonValueKind.String;

                if (hasStringValue && fileIdElement.TryGetGuid(out Guid fileId))
                {
                    AddFileLimit(maxBytesByFileId, fileId, property.Value);
                }
            }
        }
    }

    private static void AddFileLimit(Dictionary<Guid, long> maxBytesByFileId, Guid? fileId, string kind)
    {
        if (fileId is null)
        {
            return;
        }

        // Every kind used here has a limit.
        long maxBytes = FileKindHelper.GetMaxBytes(kind)!.Value;

        if (maxBytesByFileId.TryGetValue(fileId.Value, out long existingMaxBytes))
        {
            maxBytes = Math.Min(maxBytes, existingMaxBytes);
        }

        maxBytesByFileId[fileId.Value] = maxBytes;
    }

    /// <summary>
    /// The change number in a cursor, or null (start over) when there is no cursor or it is not one of ours.
    /// </summary>
    private static long? ParseCursor(string? since)
    {
        bool isChangeSeq = long.TryParse(since, NumberStyles.None, CultureInfo.InvariantCulture, out long changeSeq);

        if (!isChangeSeq)
        {
            return null;
        }

        return changeSeq;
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
