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
        public const string GetById = "public.sp_users_get_by_id";
        public const string AddUsedBytes = "public.sp_users_add_used_bytes";
        public const string Delete = "public.sp_users_delete";
    }

    public static class Files
    {
        public const string GetById = "public.sp_files_get_by_id";
        public const string GetBySha256 = "public.sp_files_get_by_sha256";
        public const string CreateIfMissing = "public.sp_files_create_if_missing";
        public const string UpdatePending = "public.sp_files_update_pending";
        public const string Confirm = "public.sp_files_confirm";
        public const string GetConfirmedByIds = "public.sp_files_get_confirmed_by_ids";
        public const string TouchConfirmed = "public.sp_files_touch_confirmed";
        public const string GetReservedBytes = "public.sp_files_get_reserved_bytes";
        public const string GetCleanupCandidates = "public.sp_files_get_cleanup_candidates";
        public const string DeleteUnused = "public.sp_files_delete_unused";
        public const string Touch = "public.sp_files_touch";
    }

    public static class Packs
    {
        public const string GetById = "public.sp_packs_get_by_id";
        public const string GetChanges = "public.sp_packs_get_changes";
        public const string Create = "public.sp_packs_create";
        public const string Update = "public.sp_packs_update";
        public const string SoftDelete = "public.sp_packs_soft_delete";
    }

    public static class Stickers
    {
        public const string GetByPackId = "public.sp_stickers_get_by_pack_id";
        public const string GetChanges = "public.sp_stickers_get_changes";
        public const string ReplaceForPack = "public.sp_stickers_replace_for_pack";
    }

    public static class StorageDeletions
    {
        public const string Enqueue = "public.sp_storage_deletions_enqueue";
        public const string GetDue = "public.sp_storage_deletions_get_due";
        public const string Delete = "public.sp_storage_deletions_delete";
        public const string RecordFailure = "public.sp_storage_deletions_record_failure";
    }
}
