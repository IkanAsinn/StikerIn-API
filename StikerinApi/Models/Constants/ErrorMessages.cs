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
    public const string InvalidUserClaim = "The access token does not contain a valid user identifier.";

    public static class Users
    {
        public const string NotFound = "User with id '{0}' was not found.";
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
