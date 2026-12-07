using StikerinApi.Models.Responses.Users;

namespace StikerinApi.Interfaces.Services;

/// <summary>
/// Owns ALL user logic: linking an Authentik subject to a local user, and reading the current user.
/// Sign-in, passwords and token issuing live in Authentik, not in this API.
/// </summary>
public interface IUserService
{
    /// <summary>
    /// Returns the local user id for the token's "sub" claim, creating the user on first sign-in.
    /// </summary>
    Task<Guid> GetOrCreateUserIdAsync(string subject, CancellationToken cancellationToken);

    /// <summary>
    /// roles are the role claims of the current access token.
    /// </summary>
    Task<UserResponse> GetCurrentUserAsync(string subject, IEnumerable<string> roles, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes all backed up data of the user: packs, stickers, file rows and the objects in the bucket.
    /// The Authentik account is not touched; signing in again starts an empty backup.
    /// </summary>
    Task DeleteCurrentUserAsync(Guid currentUserId, CancellationToken cancellationToken);
}
