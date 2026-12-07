namespace StikerinApi.Models.Constants;

/// <summary>
/// Messages returned to clients in ApiResponse.Message.
/// </summary>
public static class ResponseMessages
{
    public static class Auth
    {
        public const string Registered = "User registered successfully.";
        public const string LoggedIn = "Login successful.";
        public const string CurrentUserRetrieved = "Current user retrieved successfully.";
    }

    public static class Users
    {
        public const string Retrieved = "Users retrieved successfully.";
        public const string RolesRetrieved = "Roles retrieved successfully.";
        public const string RoleAssigned = "Role assigned successfully.";
        public const string RoleRemoved = "Role removed successfully.";
    }

    public static class Products
    {
        public const string Retrieved = "Products retrieved successfully.";
        public const string RetrievedOne = "Product retrieved successfully.";
        public const string Created = "Product created successfully.";
        public const string Updated = "Product updated successfully.";
        public const string Deleted = "Product deleted successfully.";
    }
}
