using Microsoft.AspNetCore.Identity;

namespace StikerinApi.Models.Entities;

/// <summary>
/// EF Core Identity role. Role names live in Models/Constants/Roles.cs.
/// Declares the audit fields itself because it must inherit IdentityRole (see AuditableEntity).
/// </summary>
public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole()
    {
    }

    public ApplicationRole(string roleName)
        : base(roleName)
    {
    }

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
