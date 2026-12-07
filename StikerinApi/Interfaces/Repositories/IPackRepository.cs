using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

public interface IPackRepository
{
    /// <summary>
    /// A pack of this user, soft-deleted ones included. Null when the user has no pack with this id.
    /// </summary>
    Task<Pack?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// In one snapshot: sinceChangeSeq null: every live pack. Set: every pack changed after that change
    /// number, deleted ones included. With the stickers of the live packs among them.
    /// </summary>
    Task<(IReadOnlyList<Pack> Packs, IReadOnlyList<Sticker> Stickers)> GetChangesAsync(Guid userId, long? sinceChangeSeq, CancellationToken cancellationToken);

    Task<IReadOnlyList<Sticker>> GetStickersByPackIdAsync(Guid packId, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the pack and its stickers in one transaction, which first locks the files in fileIds and marks
    /// them as used. Nothing is saved, and null is returned, when one of the files is not a confirmed file of
    /// the user, the pack id is taken or a sticker id belongs to another pack.
    /// </summary>
    Task<Pack?> CreateWithStickersAsync(Pack pack, IReadOnlyList<Sticker> stickers, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken);

    /// <summary>
    /// Updates the pack (only if its stored version equals baseVersion and it is not deleted) and replaces its
    /// stickers, in one transaction that first locks the files in fileIds and marks them as used. Nothing is
    /// saved, and null is returned, when one of the files is not a confirmed file of the user, the update
    /// matched no row or a sticker id belongs to another pack.
    /// </summary>
    Task<Pack?> UpdateWithStickersAsync(Pack pack, int baseVersion, IReadOnlyList<Sticker> stickers, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the pack deleted and removes its stickers. Null when it does not exist or is already deleted.
    /// </summary>
    Task<Pack?> SoftDeleteAsync(Pack pack, CancellationToken cancellationToken);
}
