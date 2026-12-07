using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace StikerinApi.Data;

/// <summary>
/// EF Core context used ONLY by ASP.NET Core Identity (tables live in the "identity" schema).
/// Application data is accessed through Dapper + stored procedures in Repositories.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(DatabaseSchemas.Identity);

        builder.Entity<ApplicationUser>(user =>
        {
            // The app always sets Guid.CreateVersion7(); the database default is a safety net.
            user.Property(property => property.Id).HasDefaultValueSql(DatabaseFunctions.UuidV7);
            user.Property(property => property.FirstName).HasMaxLength(ValidationLimits.PersonNameMaxLength);
            user.Property(property => property.LastName).HasMaxLength(ValidationLimits.PersonNameMaxLength);
        });

        builder.Entity<ApplicationRole>(role =>
        {
            role.Property(property => property.Id).HasDefaultValueSql(DatabaseFunctions.UuidV7);
        });
    }
}
