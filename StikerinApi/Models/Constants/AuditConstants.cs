namespace StikerinApi.Models.Constants;

public static class AuditConstants
{
    /// <summary>
    /// Written to CreatedById/UpdatedById for operations not performed by a user (startup seeding, background jobs).
    /// </summary>
    public static readonly Guid SystemUserId = Guid.Empty;
}
