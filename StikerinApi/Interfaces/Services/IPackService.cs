using StikerinApi.Models.Payloads.Packs;
using StikerinApi.Models.Responses.Packs;

namespace StikerinApi.Interfaces.Services;

/// <summary>
/// Pack backup and sync. currentUserId is the local user id (User.GetUserId()); every method only sees
/// that user's packs.
/// </summary>
public interface IPackService
{
    /// <summary>
    /// since null: every live pack (first sync or restore). since set: every pack changed after it,
    /// deleted packs included as tombstones.
    /// </summary>
    Task<PackChangesResponse> GetChangesAsync(DateTimeOffset? since, Guid currentUserId, CancellationToken cancellationToken);

    Task<PackResponse> GetByIdAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken);

    Task<PackResponse> CreateAsync(CreatePackPayload payload, Guid currentUserId, CancellationToken cancellationToken);

    Task<PackResponse> UpdateAsync(Guid id, UpdatePackPayload payload, Guid currentUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Soft delete. Deleting a pack that is already deleted succeeds and changes nothing.
    /// </summary>
    Task<PackResponse> DeleteAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken);
}
