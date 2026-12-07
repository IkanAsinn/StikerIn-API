using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

public interface IFileRepository
{
    Task<StoredFile?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    Task<StoredFile?> GetBySha256Async(Guid userId, string sha256, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the file unless the user already has one with the same sha256, and returns that user's row
    /// for the sha256 either way.
    /// </summary>
    Task<StoredFile> CreateIfMissingAsync(StoredFile file, CancellationToken cancellationToken);

    /// <summary>
    /// Updates kind and size of a pending file. Null when it is not pending.
    /// </summary>
    Task<StoredFile?> UpdatePendingAsync(StoredFile file, CancellationToken cancellationToken);

    /// <summary>
    /// In one transaction: confirms the pending file, points it at file.ObjectKey and adds file.SizeBytes to
    /// the user's used bytes. Nothing is saved, and null is returned, when the file is not pending, its
    /// declared size is not file.SizeBytes any more, or the quota has no room.
    /// </summary>
    Task<StoredFile?> ConfirmAndAddUsedBytesAsync(StoredFile file, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the file as used again, which restarts its cleanup grace period. Null when it does not exist.
    /// </summary>
    Task<StoredFile?> TouchAsync(StoredFile file, CancellationToken cancellationToken);

    /// <summary>
    /// Pending files untouched since utcPendingBefore, and confirmed files untouched since
    /// utcUnreferencedBefore that nothing points to. At most limit rows, oldest first.
    /// </summary>
    Task<IReadOnlyList<StoredFile>> GetCleanupCandidatesAsync(DateTime utcPendingBefore, DateTime utcUnreferencedBefore, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the file row if it still matches the cleanup rules, gives a confirmed file's bytes back to the
    /// quota and queues the delete of its object, in one transaction. Null when it no longer matches.
    /// </summary>
    Task<StoredFile?> DeleteUnusedAsync(StoredFile file, DateTime utcPendingBefore, DateTime utcUnreferencedBefore, CancellationToken cancellationToken);

    /// <summary>
    /// The confirmed files of this user out of ids.
    /// </summary>
    Task<IReadOnlyList<StoredFile>> GetConfirmedByIdsAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Bytes of the user's pending files touched since utcSince (their upload URL may still be in use), apart
    /// from the file with excludedSha256.
    /// </summary>
    Task<long> GetReservedBytesAsync(Guid userId, DateTime utcSince, string excludedSha256, CancellationToken cancellationToken);
}
