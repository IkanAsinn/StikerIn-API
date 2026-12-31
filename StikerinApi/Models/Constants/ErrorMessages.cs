namespace StikerinApi.Models.Constants;

/// <summary>
/// Error messages used by exceptions and error responses.
/// Messages with {0} placeholders are formatted with string.Format.
/// </summary>
public static class ErrorMessages
{
    public const string Unexpected = "An unexpected error occurred. Please try again later.";
    public const string ValidationFailed = "One or more validation errors occurred.";
    public const string Unauthorized = "You are not authorized to access this resource.";
    public const string Forbidden = "You do not have permission to access this resource.";
    public const string TooManyRequests = "Too many requests. Please slow down and try again shortly.";
    public const string InvalidUserClaim = "The access token does not contain a valid user identifier.";

    public static class Users
    {
        public const string NotFound = "User with id '{0}' was not found.";
    }

    public static class DatabaseScripts
    {
        public const string NotAcquired = "Call AcquireAsync before using the database script runner.";
        public const string Missing = "The embedded database script '{0}' was not found.";
        public const string NoRecords = "The database has tables but no records in public.schema_scripts, so its scripts were run by hand. Nothing was run. Record them first, or turn off Database:ApplyScriptsOnStartup.";
    }

    public static class Files
    {
        public const string NotFound = "File with id '{0}' was not found.";
        public const string NotUploaded = "File with id '{0}' has not been uploaded yet. PUT the bytes to the upload URL first.";
        public const string SizeMismatch = "File with id '{0}' was uploaded with {1} bytes but {2} were declared. Ask for a new upload URL and upload it again.";
        public const string QuotaExceeded = "Not enough backup space: {0} bytes needed, {1} bytes left.";
        public const string UploadChanged = "File with id '{0}' changed while it was being confirmed. Confirm it again.";
    }

    public static class Packs
    {
        public const string NotFound = "Pack with id '{0}' was not found.";
        public const string AlreadyExists = "Pack with id '{0}' already exists. Update it with PUT and its current version.";
        public const string Deleted = "Pack with id '{0}' was deleted.";
        public const string VersionConflict = "Pack with id '{0}' was changed elsewhere. You edited version {1}, the server has version {2}.";
        public const string IdsInUse = "The pack id or one of its sticker ids is already used by another pack.";
    }
}
