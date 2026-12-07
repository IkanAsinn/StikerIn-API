namespace StikerinApi.Models.Entities;

/// <summary>
/// Maps to the public.users table. Sign-in happens in Authentik; this row links the token's
/// "sub" claim (Subject) to a local id and holds the backup storage quota.
/// </summary>
public class User : AuditableEntity
{
    public Guid Id { get; set; }

    /// <summary>
    /// The "sub" claim issued by Authentik. Unique per user.
    /// </summary>
    public string Subject { get; set; } = string.Empty;

    public long QuotaBytes { get; set; }

    public long UsedBytes { get; set; }

    /// <summary>
    /// Last change number handed out for the user's packs (see Pack.ChangeSeq).
    /// </summary>
    public long ChangeSeq { get; set; }
}
