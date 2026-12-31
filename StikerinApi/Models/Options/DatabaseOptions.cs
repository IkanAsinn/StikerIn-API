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
    /// When true, the Data/Scripts files the database has not run yet are applied at startup
    /// (DatabaseScriptService). On in production. Off by default: the local Postgres container runs the
    /// scripts itself, without recording them.
    /// </summary>
    public bool ApplyScriptsOnStartup { get; set; }
}
