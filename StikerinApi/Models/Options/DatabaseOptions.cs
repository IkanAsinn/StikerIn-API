using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Database" section. Inject as IOptions&lt;DatabaseOptions&gt;.
/// </summary>
public class DatabaseOptions
{
    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// When true, EF Core Identity migrations are applied at startup.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; set; }
}
