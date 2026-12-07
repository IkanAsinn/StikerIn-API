using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Options;
using Microsoft.Extensions.Options;
using Npgsql;

namespace StikerinApi.Services;

/// <summary>
/// Cleanup rules: a pending file expires after CleanupOptions.PendingFileHours, and a confirmed file that
/// no pack or sticker points to expires after CleanupOptions.UnreferencedFileHours without use.
///
/// Deleting a file row queues the delete of its object in the same transaction (public.storage_deletions).
/// Each run then deletes the due objects from the bucket: upload keys whose URLs have expired, objects of
/// removed files and the objects of deleted accounts. A delete that fails stays queued and is tried again
/// on the next run, so the bucket never keeps an object that nothing points to. One failing file or object
/// never stops the rest of the run.
/// </summary>
public class FileCleanupService : IFileCleanupService
{
    private readonly IFileRepository _fileRepository;
    private readonly IStorageDeletionRepository _storageDeletionRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly CleanupOptions _cleanupOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<FileCleanupService> _logger;

    public FileCleanupService(
        IFileRepository fileRepository,
        IStorageDeletionRepository storageDeletionRepository,
        IFileStorageService fileStorageService,
        IOptions<CleanupOptions> cleanupOptions,
        TimeProvider timeProvider,
        ILogger<FileCleanupService> logger)
    {
        _fileRepository = fileRepository;
        _storageDeletionRepository = storageDeletionRepository;
        _fileStorageService = fileStorageService;
        _cleanupOptions = cleanupOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> CleanUpAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        int removedCount = await RemoveExpiredFilesAsync(cancellationToken);
        int deletedObjectCount = await DeleteQueuedObjectsAsync(cancellationToken);

        methodLog.LogParameter(nameof(removedCount), removedCount);
        methodLog.LogParameter(nameof(deletedObjectCount), deletedObjectCount);
        methodLog.LogSuccess();

        return removedCount;
    }

    private async Task<int> RemoveExpiredFilesAsync(CancellationToken cancellationToken)
    {
        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        DateTime utcPendingBefore = utcNow.AddHours(-_cleanupOptions.PendingFileHours);
        DateTime utcUnreferencedBefore = utcNow.AddHours(-_cleanupOptions.UnreferencedFileHours);

        IReadOnlyList<StoredFile> candidates = await _fileRepository.GetCleanupCandidatesAsync(
            utcPendingBefore,
            utcUnreferencedBefore,
            _cleanupOptions.BatchSize,
            cancellationToken);

        int removedCount = 0;

        foreach (StoredFile candidate in candidates)
        {
            candidate.UpdatedById = AuditConstants.SystemUserId;
            candidate.UtcUpdatedDate = utcNow;

            bool isRemoved = await TryRemoveFileAsync(candidate, utcPendingBefore, utcUnreferencedBefore, cancellationToken);

            if (isRemoved)
            {
                removedCount++;
            }
        }

        if (removedCount > 0)
        {
            _logger.LogInformation("File cleanup removed {RemovedCount} of {CandidateCount} candidate files", removedCount, candidates.Count);
        }

        return removedCount;
    }

    private async Task<bool> TryRemoveFileAsync(StoredFile candidate, DateTime utcPendingBefore, DateTime utcUnreferencedBefore, CancellationToken cancellationToken)
    {
        try
        {
            StoredFile? deletedFile = await _fileRepository.DeleteUnusedAsync(candidate, utcPendingBefore, utcUnreferencedBefore, cancellationToken);

            return deletedFile is not null;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            // A pack started using the file while we were deleting it: keep it.
            _logger.LogInformation("File {FileId} was referenced again during cleanup and is kept", candidate.Id);

            return false;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Nothing was deleted; the file is a candidate again on the next run.
            _logger.LogWarning(exception, "File {FileId} could not be removed and is tried again on the next run", candidate.Id);

            return false;
        }
    }

    private async Task<int> DeleteQueuedObjectsAsync(CancellationToken cancellationToken)
    {
        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        IReadOnlyList<StorageDeletion> dueDeletions = await _storageDeletionRepository.GetDueAsync(utcNow, _cleanupOptions.BatchSize, cancellationToken);

        int deletedCount = 0;

        foreach (StorageDeletion deletion in dueDeletions)
        {
            bool isDeleted = await TryDeleteQueuedObjectAsync(deletion, utcNow, cancellationToken);

            if (isDeleted)
            {
                deletedCount++;
            }
        }

        if (dueDeletions.Count > 0)
        {
            _logger.LogInformation("Storage cleanup handled {DeletedCount} of {DueCount} queued deletes", deletedCount, dueDeletions.Count);
        }

        return deletedCount;
    }

    private async Task<bool> TryDeleteQueuedObjectAsync(StorageDeletion deletion, DateTime utcNow, CancellationToken cancellationToken)
    {
        try
        {
            if (deletion.IsPrefix)
            {
                await _fileStorageService.DeleteObjectsByPrefixAsync(deletion.ObjectKey, cancellationToken);
            }
            else
            {
                await _fileStorageService.DeleteObjectAsync(deletion.ObjectKey, cancellationToken);
            }

            await _storageDeletionRepository.DeleteAsync(deletion, cancellationToken);

            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Queued storage delete {StorageDeletionId} failed after {AttemptCount} earlier attempts and is tried again on the next run", deletion.Id, deletion.AttemptCount);

            deletion.UpdatedById = AuditConstants.SystemUserId;
            deletion.UtcUpdatedDate = utcNow;

            await _storageDeletionRepository.RecordFailureAsync(deletion, cancellationToken);

            return false;
        }
    }
}
