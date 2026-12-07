namespace StikerinApi.Models.Constants;

/// <summary>
/// Application roles (RBAC). Authorization is role based only — never add permission based checks.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";

    /// <summary>
    /// Comma separated list for [Authorize(Roles = ...)] where any of the roles is allowed.
    /// </summary>
    public const string AdminOrUser = Admin + "," + User;

    /// <summary>
    /// Role assigned to every newly registered user.
    /// </summary>
    public const string Default = User;

    /// <summary>
    /// Every role that is seeded into the database at startup.
    /// </summary>
    public static readonly IReadOnlyList<string> All = new List<string>
    {
        Admin,
        User
    };
}
