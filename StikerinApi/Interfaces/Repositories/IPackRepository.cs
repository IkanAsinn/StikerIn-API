using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

public interface IPackRepository
{
    /// <summary>
    /// A pack of this user, soft-deleted ones included. Null when the user has no pack with this id.
    /// </summary>
    Task<Pack?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// since null: every live pack. since set: every pack changed after it, deleted ones included.
    /// </summary>
    Task<IReadOnlyList<Pack>> GetChangedSinceAsync(Guid userId, DateTime? since, CancellationToken cancellationToken);

    Task<IReadOnlyList<Sticker>> GetStickersByPackIdAsync(Guid packId, CancellationToken cancellationToken);

    /// <summary>
    /// The stickers of the live packs that GetChangedSinceAsync returns for the same arguments.
    /// </summary>
    Task<IReadOnlyList<Sticker>> GetStickersChangedSinceAsync(Guid userId, DateTime? since, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the pack and its stickers in one transaction. Nothing is saved, and null is returned, when the
    /// pack id is taken or a sticker id belongs to another pack.
    /// </summary>
    Task<Pack?> CreateWithStickersAsync(Pack pack, IReadOnlyList<Sticker> stickers, CancellationToken cancellationToken);

    /// <summary>
    /// Updates the pack (only if its stored version equals baseVersion and it is not deleted) and replaces its
    /// stickers, in one transaction. Nothing is saved, and null is returned, when the update matched no row or
    /// a sticker id belongs to another pack.
    /// </summary>
    Task<Pack?> UpdateWithStickersAsync(Pack pack, int baseVersion, IReadOnlyList<Sticker> stickers, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the pack deleted and removes its stickers. Null when it does not exist or is already deleted.
    /// </summary>
    Task<Pack?> SoftDeleteAsync(Pack pack, CancellationToken cancellationToken);
}
