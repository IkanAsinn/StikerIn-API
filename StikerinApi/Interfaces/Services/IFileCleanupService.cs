namespace StikerinApi.Interfaces.Services;

/// <summary>
/// Removes abandoned uploads and files nothing points to any more, and gives their bytes back to the quota.
/// Run by FileCleanupWorker. Deleted packs themselves are never removed (they are sync tombstones).
/// </summary>
public interface IFileCleanupService
{
    /// <summary>
    /// One cleanup pass over at most CleanupOptions.BatchSize files. Returns how many files were removed.
    /// </summary>
    Task<int> CleanUpAsync(CancellationToken cancellationToken);
}
