namespace StikerinApi.Models.Constants;

/// <summary>
/// Stored procedure names. In PostgreSQL these are implemented as functions and executed through
/// Npgsql's stored procedure compatibility mode (enabled in Program.cs), which turns
/// CommandType.StoredProcedure into "SELECT * FROM function(...)".
/// </summary>
public static class StoredProcedures
{
    public static class Users
    {
        public const string GetBySubject = "public.sp_users_get_by_subject";
        public const string CreateIfMissing = "public.sp_users_create_if_missing";
    }
}
