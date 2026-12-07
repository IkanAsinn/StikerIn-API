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

    public static class Packs
    {
        public const string GetById = "public.sp_packs_get_by_id";
        public const string GetChangedSince = "public.sp_packs_get_changed_since";
        public const string Create = "public.sp_packs_create";
        public const string Update = "public.sp_packs_update";
        public const string SoftDelete = "public.sp_packs_soft_delete";
    }

    public static class Stickers
    {
        public const string GetByPackId = "public.sp_stickers_get_by_pack_id";
        public const string GetChangedSince = "public.sp_stickers_get_changed_since";
        public const string ReplaceForPack = "public.sp_stickers_replace_for_pack";
    }
}
