using System.Security.Claims;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace StikerinApi.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Reads the local user id (public.users.id) that CurrentUserMiddleware added to the principal.
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        string? userIdValue = principal.FindFirstValue(CustomClaimTypes.UserId);

        if (!Guid.TryParse(userIdValue, out Guid userId))
        {
            throw new UnauthorizedException(ErrorMessages.InvalidUserClaim);
        }

        return userId;
    }

    /// <summary>
    /// Reads the "sub" claim issued by Authentik.
    /// </summary>
    public static string GetSubject(this ClaimsPrincipal principal)
    {
        string? subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new UnauthorizedException(ErrorMessages.InvalidUserClaim);
        }

        return subject;
    }

    /// <summary>
    /// Reads the role claims of the access token.
    /// </summary>
    public static IReadOnlyList<string> GetRoles(this ClaimsPrincipal principal)
    {
        List<string> roles = new List<string>();

        foreach (Claim roleClaim in principal.FindAll(CustomClaimTypes.Roles))
        {
            roles.Add(roleClaim.Value);
        }

        return roles;
    }
}
