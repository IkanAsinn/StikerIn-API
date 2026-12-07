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
/// The row is deleted first (the database checks the rules again at that moment), then the object.
/// If deleting the object fails, an orphan object is left in the bucket, but no row ever points to a
/// missing object.
/// </summary>
public class FileCleanupService : IFileCleanupService
{
    private readonly IFileRepository _fileRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly CleanupOptions _cleanupOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<FileCleanupService> _logger;

    public FileCleanupService(
        IFileRepository fileRepository,
        IFileStorageService fileStorageService,
        IOptions<CleanupOptions> cleanupOptions,
        TimeProvider timeProvider,
        ILogger<FileCleanupService> logger)
    {
        _fileRepository = fileRepository;
        _fileStorageService = fileStorageService;
        _cleanupOptions = cleanupOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> CleanUpAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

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

            bool isRemoved = await RemoveFileAsync(candidate, utcPendingBefore, utcUnreferencedBefore, cancellationToken);

            if (isRemoved)
            {
                removedCount++;
            }
        }

        if (removedCount > 0)
        {
            _logger.LogInformation("File cleanup removed {RemovedCount} of {CandidateCount} candidate files", removedCount, candidates.Count);
        }

        methodLog.LogParameter(nameof(removedCount), removedCount);
        methodLog.LogSuccess();

        return removedCount;
    }

    private async Task<bool> RemoveFileAsync(StoredFile candidate, DateTime utcPendingBefore, DateTime utcUnreferencedBefore, CancellationToken cancellationToken)
    {
        StoredFile? deletedFile;

        try
        {
            deletedFile = await _fileRepository.DeleteUnusedAsync(candidate, utcPendingBefore, utcUnreferencedBefore, cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            // A pack started using the file while we were deleting it: keep it.
            _logger.LogInformation("File {FileId} was referenced again during cleanup and is kept", candidate.Id);

            return false;
        }

        if (deletedFile is null)
        {
            return false;
        }

        await _fileStorageService.DeleteObjectAsync(deletedFile.ObjectKey, cancellationToken);

        return true;
    }
}
