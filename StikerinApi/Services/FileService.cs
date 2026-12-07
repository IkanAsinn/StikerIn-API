using StikerinApi.Extensions;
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
/// The sha256 is declared by the phone and not recomputed here. It only decides whether the same user's
/// earlier upload can be reused, so a wrong value can only hurt that user's own backup. The size, which
/// the quota depends on, is checked against the object in the bucket.
/// </summary>
public class FileService : IFileService
{
    private readonly IFileRepository _fileRepository;
    private readonly IUserRepository _userRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly StorageOptions _storageOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<FileService> _logger;

    public FileService(
        IFileRepository fileRepository,
        IUserRepository userRepository,
        IFileStorageService fileStorageService,
        IOptions<StorageOptions> storageOptions,
        TimeProvider timeProvider,
        ILogger<FileService> logger)
    {
        _fileRepository = fileRepository;
        _userRepository = userRepository;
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
            // The phone is about to use these bytes again: restart the cleanup grace period so the file
            // is not removed as unreferenced before the pack that uses it is saved.
            existingFile.UpdatedById = currentUserId;
            existingFile.UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime;

            StoredFile touchedFile = await _fileRepository.TouchAsync(existingFile, cancellationToken) ?? existingFile;

            methodLog.LogParameter(nameof(touchedFile.Id), touchedFile.Id);
            methodLog.LogSuccess();

            return FileMapper.ToUploadResponse(touchedFile, true, null, null);
        }

        await EnsureQuotaHasRoomAsync(currentUserId, requestedFile.SizeBytes, cancellationToken);

        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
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
        string uploadUrl = await _fileStorageService.GetUploadUrlAsync(pendingFile.ObjectKey, utcExpiryDate);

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

        long? uploadedSizeBytes = await _fileStorageService.GetObjectSizeAsync(file.ObjectKey, cancellationToken);

        if (uploadedSizeBytes is null)
        {
            throw new ConflictException(string.Format(ErrorMessages.Files.NotUploaded, id));
        }

        if (uploadedSizeBytes.Value != file.SizeBytes)
        {
            // The object does not match what was declared (and charged against the quota): drop it.
            await _fileStorageService.DeleteObjectAsync(file.ObjectKey, cancellationToken);

            throw new BadRequestException(string.Format(ErrorMessages.Files.SizeMismatch, id, uploadedSizeBytes.Value, file.SizeBytes));
        }

        file.Status = FileStatuses.Confirmed;
        file.UpdatedById = currentUserId;
        file.UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime;

        StoredFile? confirmedFile = await _fileRepository.UpdateStatusAndAddUsedBytesAsync(file, cancellationToken);

        if (confirmedFile is null)
        {
            confirmedFile = await HandleConfirmRefusedAsync(file, currentUserId, cancellationToken);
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
        requestedFile.ObjectKey = string.Format(StorageConstants.ObjectKeyFormat, currentUserId, fileId);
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
    /// The file was not pending any more (confirmed by a parallel request), or the quota had no room.
    /// Returns the file in the first case and throws in the second.
    /// </summary>
    private async Task<StoredFile> HandleConfirmRefusedAsync(StoredFile file, Guid currentUserId, CancellationToken cancellationToken)
    {
        StoredFile currentFile = await GetExistingFileAsync(file.Id, currentUserId, cancellationToken);

        if (currentFile.Status == FileStatuses.Confirmed)
        {
            return currentFile;
        }

        // Do not keep bytes the user has no room for. The row stays pending and can be uploaded again later.
        await _fileStorageService.DeleteObjectAsync(currentFile.ObjectKey, cancellationToken);

        long remainingBytes = await GetRemainingBytesAsync(currentUserId, cancellationToken);

        throw new QuotaExceededException(string.Format(ErrorMessages.Files.QuotaExceeded, currentFile.SizeBytes, remainingBytes));
    }

    private async Task EnsureQuotaHasRoomAsync(Guid currentUserId, long sizeBytes, CancellationToken cancellationToken)
    {
        long remainingBytes = await GetRemainingBytesAsync(currentUserId, cancellationToken);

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

    private static void ValidateKindAndSize(string kind, long sizeBytes)
    {
        long? maxBytes = GetMaxBytes(kind);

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

    /// <summary>
    /// The size limit of a kind, or null for an unknown kind.
    /// </summary>
    private static long? GetMaxBytes(string kind)
    {
        switch (kind)
        {
            case FileKinds.Source:
                return ValidationLimits.MaxSourceFileBytes;
            case FileKinds.Mask:
                return ValidationLimits.MaxMaskFileBytes;
            case FileKinds.LayerImage:
                return ValidationLimits.MaxLayerImageFileBytes;
            case FileKinds.Font:
                return ValidationLimits.MaxFontFileBytes;
            case FileKinds.Tray:
                return ValidationLimits.MaxTrayFileBytes;
            default:
                return null;
        }
    }
}
