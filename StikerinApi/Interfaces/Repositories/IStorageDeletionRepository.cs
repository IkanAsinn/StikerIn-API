using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

public interface IStorageDeletionRepository
{
    /// <summary>
    /// Queues the delete of an object or prefix. When it is already queued, the later due date is kept.
    /// </summary>
    Task<StorageDeletion> EnqueueAsync(StorageDeletion deletion, CancellationToken cancellationToken);

    /// <summary>
    /// Queued deletes due at utcNow, at most limit rows, oldest due first.
    /// </summary>
    Task<IReadOnlyList<StorageDeletion>> GetDueAsync(DateTime utcNow, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a done row, unless it was queued again with a later due date. Returns the rows removed (0 or 1).
    /// </summary>
    Task<int> DeleteAsync(StorageDeletion deletion, CancellationToken cancellationToken);

    /// <summary>
    /// Counts a failed attempt. Null when the row is gone.
    /// </summary>
    Task<StorageDeletion?> RecordFailureAsync(StorageDeletion deletion, CancellationToken cancellationToken);
}
