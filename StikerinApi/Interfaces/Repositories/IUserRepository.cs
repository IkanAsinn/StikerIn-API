using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

public interface IUserRepository
{
    Task<User?> GetBySubjectAsync(string subject, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the user with their packs, stickers and file rows. Returns the number of deleted users.
    /// </summary>
    Task<int> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the user unless one with the same subject exists, and returns the stored row either way.
    /// </summary>
    Task<User> CreateIfMissingAsync(User user, CancellationToken cancellationToken);
}
