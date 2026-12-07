using StikerinApi.Models.Payloads.Auth;
using StikerinApi.Models.Payloads.Users;
using StikerinApi.Models.Responses.Auth;
using StikerinApi.Models.Responses.Users;

namespace StikerinApi.Interfaces.Services;

/// <summary>
/// Owns ALL identity related logic: registration, login, JWT creation, users, roles and seeding.
/// </summary>
public interface IIdentityService
{
    Task<UserResponse> RegisterAsync(RegisterPayload payload);

    Task<AuthResponse> LoginAsync(LoginPayload payload);

    Task<UserResponse> GetUserByIdAsync(Guid userId);

    Task<IReadOnlyList<UserResponse>> GetUsersAsync();

    Task<IReadOnlyList<string>> GetRolesAsync();

    /// <summary>currentUserId is the user performing the action; it is written to the audit fields.</summary>
    Task<UserResponse> AssignRoleAsync(Guid userId, AssignRolePayload payload, Guid currentUserId);

    /// <summary>currentUserId is the user performing the action; it is written to the audit fields.</summary>
    Task<UserResponse> RemoveRoleAsync(Guid userId, string roleName, Guid currentUserId);

    /// <summary>
    /// Creates every role in Roles.All and the optional admin user from IdentitySeedOptions.
    /// </summary>
    Task SeedAsync();
}
