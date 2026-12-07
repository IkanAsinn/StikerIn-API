using Microsoft.AspNetCore.Identity;

namespace StikerinApi.Models.Entities;

/// <summary>
/// EF Core Identity user. Managed only through IdentityService.
/// Declares the audit fields itself because it must inherit IdentityUser (see AuditableEntity).
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
