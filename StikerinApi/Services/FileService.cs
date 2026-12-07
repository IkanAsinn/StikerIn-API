using StikerinApi.Extensions;
using StikerinApi.Helpers;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Mappers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Options;
using StikerinApi.Models.Payloads.Files;
using StikerinApi.Models.Responses.Files;
using Microsoft.Extensions.Options;

namespace StikerinApi.Services;

/// <summary>
/// File rules: allowed kinds and sizes, one row per content per user (sha256), quota checks, and the
/// pending → confirmed step that verifies the uploaded object before it counts.
///
/// The phone uploads to an upload key, through a URL that only accepts the declared size. Confirm copies
/// the object to a new final key that no upload URL is ever signed for, so a confirmed file can never be
/// overwritten, and charges the size checked in the bucket. Upload keys are queued for deletion once
/// their URLs have expired. While its URL is valid, a pending upload counts against the quota.
///
/// The sha256 is declared by the phone and not recomputed here. It only decides whether the same user's
/// earlier upload can be reused, so a wrong value can only hurt that user's own backup.
/// </summary>
public class FileService : IFileService
{
    private readonly IFileRepository _fileRepository;
    private readonly IUserRepository _userRepository;
    private readonly IStorageDeletionRepository _storageDeletionRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly StorageOptions _storageOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<FileService> _logger;

    public FileService(
        IFileRepository fileRepository,
        IUserRepository userRepository,
        IStorageDeletionRepository storageDeletionRepository,
        IFileStorageService fileStorageService,
        IOptions<StorageOptions> storageOptions,
        TimeProvider timeProvider,
        ILogger<FileService> logger)
    {
        _fileRepository = fileRepository;
        _userRepository = userRepository;
        _storageDeletionRepository = storageDeletionRepository;
        _fileStorageService = fileStorageService;
        _storageOptions = storageOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<FileUploadResponse> CreateUploadAsync(CreateFileUploadPayload payload, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(currentUserId), currentUserId);
        methodLog.LogParameter(nameof(payload.Kind), payload.Kind);
        methodLog.LogParameter(nameof(payload.SizeBytes), payload.SizeBytes);

        StoredFile requestedFile = FileMapper.ToEntity(payload);
        requestedFile.Sha256 = requestedFile.Sha256.ToLowerInvariant();

        ValidateKindAndSize(requestedFile.Kind, requestedFile.SizeBytes);

        StoredFile? existingFile = await _fileRepository.GetBySha256Async(currentUserId, requestedFile.Sha256, cancellationToken);

        if (existingFile is not null && existingFile.Status == FileStatuses.Confirmed)
        {
            // The stored bytes must fit the kind asked for too, whatever size the request declared.
            ValidateKindAndSize(requestedFile.Kind, existingFile.SizeBytes);

            // The phone is about to use these bytes again: restart the cleanup grace period so the file
            // is not removed as unreferenced before the pack that uses it is saved.
            existingFile.UpdatedById = currentUserId;
            existingFile.UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime;

            StoredFile touchedFile = await _fileRepository.TouchAsync(existingFile, cancellationToken) ?? existingFile;

            methodLog.LogParameter(nameof(touchedFile.Id), touchedFile.Id);
            methodLog.LogSuccess();

            return FileMapper.ToUploadResponse(touchedFile, true, null, null);
        }

        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        await EnsureQuotaHasRoomAsync(currentUserId, requestedFile.SizeBytes, requestedFile.Sha256, utcNow, cancellationToken);

        StoredFile pendingFile;

        if (existingFile is null)
        {
            pendingFile = await CreatePendingFileAsync(requestedFile, currentUserId, utcNow, cancellationToken);
        }
        else
        {
            pendingFile = await RedeclarePendingFileAsync(existingFile, requestedFile, currentUserId, utcNow, cancellationToken);
        }

        // Another request may have confirmed the same content in the meantime.
        if (pendingFile.Status == FileStatuses.Confirmed)
        {
            methodLog.LogParameter(nameof(pendingFile.Id), pendingFile.Id);
            methodLog.LogSuccess();

            return FileMapper.ToUploadResponse(pendingFile, true, null, null);
        }

        DateTime utcExpiryDate = utcNow.AddMinutes(_storageOptions.PresignedUrlExpiryMinutes);
        string uploadObjectKey = GetUploadObjectKey(pendingFile);

        // Whatever happens to the upload, its key is removed once this URL can no longer be used.
        await QueueUploadKeyDeletionAsync(uploadObjectKey, utcExpiryDate, currentUserId, utcNow, cancellationToken);

        string uploadUrl = await _fileStorageService.GetUploadUrlAsync(uploadObjectKey, pendingFile.SizeBytes, utcExpiryDate);

        methodLog.LogParameter(nameof(pendingFile.Id), pendingFile.Id);
        methodLog.LogSuccess();

        return FileMapper.ToUploadResponse(pendingFile, false, uploadUrl, utcExpiryDate);
    }

    public async Task<FileResponse> ConfirmAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        StoredFile file = await GetExistingFileAsync(id, currentUserId, cancellationToken);

        if (file.Status == FileStatuses.Confirmed)
        {
            methodLog.LogSuccess();

            return FileMapper.ToResponse(file);
        }

        string uploadObjectKey = GetUploadObjectKey(file);
        long? uploadedSizeBytes = await _fileStorageService.GetObjectSizeAsync(uploadObjectKey, cancellationToken);

        if (uploadedSizeBytes is null)
        {
            throw new ConflictException(string.Format(ErrorMessages.Files.NotUploaded, id));
        }

        if (uploadedSizeBytes.Value != file.SizeBytes)
        {
            // The object does not match what was declared (and charged against the quota): drop it.
            await _fileStorageService.DeleteObjectAsync(uploadObjectKey, cancellationToken);

            throw new BadRequestException(string.Format(ErrorMessages.Files.SizeMismatch, id, uploadedSizeBytes.Value, file.SizeBytes));
        }

        // A new key per confirm: a confirm running in parallel never writes over the key that wins.
        string confirmedObjectKey = string.Format(StorageConstants.ConfirmedObjectKeyFormat, currentUserId, file.Id, Guid.CreateVersion7());

        await _fileStorageService.CopyObjectAsync(uploadObjectKey, confirmedObjectKey, cancellationToken);

        long? copiedSizeBytes = await _fileStorageService.GetObjectSizeAsync(confirmedObjectKey, cancellationToken);

        if (copiedSizeBytes != file.SizeBytes)
        {
            // Uploaded again between the check and the copy.
            await _fileStorageService.DeleteObjectAsync(confirmedObjectKey, CancellationToken.None);

            throw new ConflictException(string.Format(ErrorMessages.Files.UploadChanged, id));
        }

        file.ObjectKey = confirmedObjectKey;
        file.UpdatedById = currentUserId;
        file.UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime;

        StoredFile? confirmedFile = await _fileRepository.ConfirmAndAddUsedBytesAsync(file, cancellationToken);

        if (confirmedFile is null)
        {
            // Not ours to keep: another confirm won, or the file cannot be confirmed (see below).
            await _fileStorageService.DeleteObjectAsync(confirmedObjectKey, CancellationToken.None);

            confirmedFile = await HandleConfirmRefusedAsync(file, currentUserId, cancellationToken);
        }
        else
        {
            // Queued for when the URL expires as well; removing it now just frees the space sooner.
            await _fileStorageService.DeleteObjectAsync(uploadObjectKey, cancellationToken);
        }

        _logger.LogInformation("File {FileId} confirmed with {SizeBytes} bytes", confirmedFile.Id, confirmedFile.SizeBytes);
        methodLog.LogSuccess();

        return FileMapper.ToResponse(confirmedFile);
    }

    public async Task<FileDownloadResponse> CreateDownloadAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        StoredFile file = await GetExistingFileAsync(id, currentUserId, cancellationToken);

        if (file.Status != FileStatuses.Confirmed)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Files.NotFound, id));
        }

        DateTime utcExpiryDate = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(_storageOptions.PresignedUrlExpiryMinutes);
        string downloadUrl = await _fileStorageService.GetDownloadUrlAsync(file.ObjectKey, utcExpiryDate);

        methodLog.LogSuccess();

        return FileMapper.ToDownloadResponse(file, downloadUrl, utcExpiryDate);
    }

    private async Task<StoredFile> GetExistingFileAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken)
    {
        StoredFile? file = await _fileRepository.GetByIdAsync(id, currentUserId, cancellationToken);

        if (file is null)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Files.NotFound, id));
        }

        return file;
    }

    private async Task<StoredFile> CreatePendingFileAsync(StoredFile requestedFile, Guid currentUserId, DateTime utcNow, CancellationToken cancellationToken)
    {
        Guid fileId = Guid.CreateVersion7();

        requestedFile.Id = fileId;
        requestedFile.UserId = currentUserId;
        requestedFile.ObjectKey = string.Format(StorageConstants.UploadObjectKeyFormat, currentUserId, fileId);
        requestedFile.Status = FileStatuses.Pending;
        requestedFile.CreatedById = currentUserId;
        requestedFile.UtcCreatedDate = utcNow;

        // Returns the row that won when two requests register the same content at once.
        return await _fileRepository.CreateIfMissingAsync(requestedFile, cancellationToken);
    }

    /// <summary>
    /// A pending file with the same content exists: a retried upload. Its kind and size are taken from
    /// the new request, so a wrong size declared earlier does not block the file forever.
    /// </summary>
    private async Task<StoredFile> RedeclarePendingFileAsync(
        StoredFile existingFile,
        StoredFile requestedFile,
        Guid currentUserId,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        existingFile.Kind = requestedFile.Kind;
        existingFile.SizeBytes = requestedFile.SizeBytes;
        existingFile.UpdatedById = currentUserId;
        existingFile.UtcUpdatedDate = utcNow;

        StoredFile? updatedFile = await _fileRepository.UpdatePendingAsync(existingFile, cancellationToken);

        if (updatedFile is not null)
        {
            return updatedFile;
        }

        // It stopped being pending in the meantime, i.e. it was confirmed: return it as it is now.
        return await GetExistingFileAsync(existingFile.Id, currentUserId, cancellationToken);
    }

    /// <summary>
    /// The file was not pending any more (confirmed by a parallel request), its declared size changed
    /// meanwhile, or the quota had no room. Returns the file in the first case and throws otherwise.
    /// </summary>
    private async Task<StoredFile> HandleConfirmRefusedAsync(StoredFile file, Guid currentUserId, CancellationToken cancellationToken)
    {
        StoredFile currentFile = await GetExistingFileAsync(file.Id, currentUserId, cancellationToken);

        if (currentFile.Status == FileStatuses.Confirmed)
        {
            return currentFile;
        }

        if (currentFile.SizeBytes != file.SizeBytes)
        {
            // Asked for again with another size while this confirm ran: confirm against the new size.
            throw new ConflictException(string.Format(ErrorMessages.Files.UploadChanged, file.Id));
        }

        // Do not keep bytes the user has no room for. The row stays pending and can be uploaded again later.
        await _fileStorageService.DeleteObjectAsync(GetUploadObjectKey(currentFile), cancellationToken);

        long remainingBytes = await GetRemainingBytesAsync(currentUserId, cancellationToken);

        throw new QuotaExceededException(string.Format(ErrorMessages.Files.QuotaExceeded, currentFile.SizeBytes, remainingBytes));
    }

    /// <summary>
    /// The upload must fit next to the confirmed files and the other uploads whose URL may still be in use.
    /// </summary>
    private async Task EnsureQuotaHasRoomAsync(Guid currentUserId, long sizeBytes, string sha256, DateTime utcNow, CancellationToken cancellationToken)
    {
        DateTime utcReservedSince = utcNow.AddMinutes(-_storageOptions.PresignedUrlExpiryMinutes);
        long reservedBytes = await _fileRepository.GetReservedBytesAsync(currentUserId, utcReservedSince, sha256, cancellationToken);
        long remainingBytes = Math.Max(0, await GetRemainingBytesAsync(currentUserId, cancellationToken) - reservedBytes);

        if (sizeBytes > remainingBytes)
        {
            throw new QuotaExceededException(string.Format(ErrorMessages.Files.QuotaExceeded, sizeBytes, remainingBytes));
        }
    }

    private async Task<long> GetRemainingBytesAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        User? user = await _userRepository.GetByIdAsync(currentUserId, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException(ErrorMessages.InvalidUserClaim);
        }

        return Math.Max(0, user.QuotaBytes - user.UsedBytes);
    }

    private static string GetUploadObjectKey(StoredFile file)
    {
        return string.Format(StorageConstants.UploadObjectKeyFormat, file.UserId, file.Id);
    }

    /// <summary>
    /// Queues the delete of an upload key for after its URL expires, with the URL's lifetime again as margin
    /// for clock differences between the API and the storage.
    /// </summary>
    private async Task QueueUploadKeyDeletionAsync(string uploadObjectKey, DateTime utcExpiryDate, Guid currentUserId, DateTime utcNow, CancellationToken cancellationToken)
    {
        StorageDeletion deletion = new StorageDeletion
        {
            ObjectKey = uploadObjectKey,
            IsPrefix = false,
            UtcDueDate = utcExpiryDate.AddMinutes(_storageOptions.PresignedUrlExpiryMinutes),
            CreatedById = currentUserId,
            UtcCreatedDate = utcNow
        };

        await _storageDeletionRepository.EnqueueAsync(deletion, cancellationToken);
    }

    private static void ValidateKindAndSize(string kind, long sizeBytes)
    {
        long? maxBytes = FileKindHelper.GetMaxBytes(kind);

        if (maxBytes is null)
        {
            throw new BadRequestException(ErrorMessages.ValidationFailed, new List<string> { ValidationMessages.Files.KindInvalid });
        }

        if (sizeBytes > maxBytes.Value)
        {
            string error = string.Format(ValidationMessages.Files.TooLarge, kind, maxBytes.Value);

            throw new BadRequestException(ErrorMessages.ValidationFailed, new List<string> { error });
        }
    }
}
