namespace StikerinApi.Models.Constants;

/// <summary>
/// Application roles (RBAC). Authorization is role based only — never add permission based checks.
/// Roles are assigned in Authentik and arrive in the access token's "roles" claim
/// (see the "stikerin-roles" scope mapping in README.md). The API does not store roles.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";

    /// <summary>
    /// Comma separated list for [Authorize(Roles = ...)] where any of the roles is allowed.
    /// </summary>
    public const string AdminOrUser = Admin + "," + User;
}
