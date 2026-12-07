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

    public static class Auth
    {
        public const string InvalidCredentials = "Invalid email or password.";
        public const string AccountLocked = "The account is locked. Please try again later.";
        public const string EmailAlreadyRegistered = "The email '{0}' is already registered.";
        public const string RegistrationFailed = "User registration failed.";
    }

    public static class Users
    {
        public const string NotFound = "User with id '{0}' was not found.";
        public const string RoleNotFound = "Role '{0}' does not exist.";
        public const string RoleAlreadyAssigned = "User already has the role '{0}'.";
        public const string RoleNotAssigned = "User does not have the role '{0}'.";
        public const string RoleUpdateFailed = "Failed to update user roles.";
        public const string RoleSeedFailed = "Failed to create role '{0}'.";
        public const string AdminSeedFailed = "Failed to create the seed admin user.";
    }

    public static class Products
    {
        public const string NotFound = "Product with id '{0}' was not found.";
        public const string NameAlreadyExists = "A product named '{0}' already exists.";
    }
}
