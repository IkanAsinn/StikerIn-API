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
    /// In one transaction: moves the pending file to file.Status and adds its size to the user's used bytes.
    /// Nothing is saved, and null is returned, when the file is not pending or the quota has no room.
    /// </summary>
    Task<StoredFile?> UpdateStatusAndAddUsedBytesAsync(StoredFile file, CancellationToken cancellationToken);

    /// <summary>
    /// The ids, out of ids, of this user's files that have the given status.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetIdsByStatusAsync(Guid userId, IReadOnlyCollection<Guid> ids, string status, CancellationToken cancellationToken);
}
