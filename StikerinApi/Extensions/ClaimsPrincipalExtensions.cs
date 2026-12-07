using System.Security.Claims;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace StikerinApi.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Reads the user id from the "sub" claim of the access token.
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        string? subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(subject, out Guid userId))
        {
            throw new UnauthorizedException(ErrorMessages.InvalidUserClaim);
        }

        return userId;
    }
}
