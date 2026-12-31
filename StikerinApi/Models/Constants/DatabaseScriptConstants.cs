namespace StikerinApi.Models.Constants;

/// <summary>
/// The startup runner for Data/Scripts. The scripts are embedded in the assembly under
/// <see cref="ResourcePrefix"/>; each one runs once and is recorded in public.schema_scripts. The SQL below
/// is the runner's own bootstrap: it must work before any stored procedure exists, so it is plain SQL.
/// </summary>
public static class DatabaseScriptConstants
{
    /// <summary>
    /// LogicalName prefix of the embedded scripts (StikerinApi.csproj).
    /// </summary>
    public const string ResourcePrefix = "DatabaseScripts/";

    /// <summary>
    /// A session lock, so two API instances starting together never run the same script twice.
    /// The number itself has no meaning.
    /// </summary>
    public const long AdvisoryLockKey = 7_301_200_010;

    public const string Lock = "SELECT pg_advisory_lock(@p_key)";

    public const string Unlock = "SELECT pg_advisory_unlock(@p_key)";

    public const string CreateTrackingTable = """
        CREATE TABLE IF NOT EXISTS public.schema_scripts (
            id               uuid        PRIMARY KEY DEFAULT uuidv7(),
            script_name      text        NOT NULL UNIQUE,
            created_by_id    uuid        NOT NULL,
            utc_created_date timestamptz NOT NULL,
            updated_by_id    uuid        NULL,
            utc_updated_date timestamptz NULL)
        """;

    public const string GetAppliedNames = "SELECT script_name FROM public.schema_scripts";

    /// <summary>
    /// True when the first script has run, whether or not it was recorded.
    /// </summary>
    public const string HasTables = "SELECT to_regclass('public.users') IS NOT NULL";

    public const string RecordApplied = """
        INSERT INTO public.schema_scripts (id, script_name, created_by_id, utc_created_date)
        VALUES (@p_id, @p_script_name, @p_created_by_id, @p_utc_created_date)
        """;
}
