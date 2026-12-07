namespace StikerinApi.Models.Entities;

/// <summary>
/// Maps to the public.packs table. The id is generated on the phone (UUIDv7).
/// </summary>
public class Pack : AuditableEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public bool IsAnimated { get; set; }

    public Guid? TrayFileId { get; set; }

    /// <summary>
    /// Starts at 1 and goes up by one on every change. Clients send the version they edited to detect conflicts.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// Set when the pack is deleted. The row stays as a tombstone so other devices learn about the delete.
    /// </summary>
    public DateTime? UtcDeletedDate { get; set; }

    /// <summary>
    /// The user's change number of this pack's last create, update or delete. The sync cursor is built from it.
    /// </summary>
    public long ChangeSeq { get; set; }
}
