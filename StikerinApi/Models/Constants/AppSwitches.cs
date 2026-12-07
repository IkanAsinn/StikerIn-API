namespace StikerinApi.Models.Constants;

/// <summary>
/// AppContext switches set at startup.
/// </summary>
public static class AppSwitches
{
    /// <summary>
    /// Makes CommandType.StoredProcedure execute "SELECT * FROM function(...)" so that
    /// PostgreSQL functions can return result sets to Dapper.
    /// </summary>
    public const string NpgsqlStoredProcedureCompatMode = "Npgsql.EnableStoredProcedureCompatMode";
}
