namespace StikerinApi.Models.Constants;

/// <summary>
/// appsettings.json section names bound to the classes in Models/Options.
/// </summary>
public static class ConfigurationSections
{
    public const string Database = "Database";
    public const string Auth = "Auth";
    public const string Quota = "Quota";
    public const string Sync = "Sync";
    public const string Storage = "Storage";
    public const string Cleanup = "Cleanup";
    public const string RateLimit = "RateLimit";
    public const string OpenTelemetry = "OpenTelemetry";
}
