using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

public interface IUserRepository
{
    Task<User?> GetBySubjectAsync(string subject, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the user with their packs, stickers and file rows and, in the same transaction, queues the
    /// delete of every object under objectKeyPrefixes, due at utcDueDate. Returns the number of deleted users.
    /// </summary>
    Task<int> DeleteAsync(Guid id, IReadOnlyList<string> objectKeyPrefixes, DateTime utcDueDate, DateTime utcNow, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the user unless one with the same subject exists, and returns the stored row either way.
    /// </summary>
    Task<User> CreateIfMissingAsync(User user, CancellationToken cancellationToken);
}
