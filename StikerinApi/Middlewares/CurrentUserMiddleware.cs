using System.Security.Claims;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;

namespace StikerinApi.Middlewares;

/// <summary>
/// Runs after authentication. For a signed-in request it links the token's "sub" claim to a local user
/// (creating the user on first sign-in) and adds the local id as the CustomClaimTypes.UserId claim,
/// so controllers can read it with User.GetUserId().
/// </summary>
public class CurrentUserMiddleware
{
    private readonly RequestDelegate _next;

    public CurrentUserMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IUserService userService)
    {
        ClaimsPrincipal principal = context.User;
        bool isAuthenticated = principal.Identity is not null && principal.Identity.IsAuthenticated;

        if (isAuthenticated && principal.Identity is ClaimsIdentity identity)
        {
            string subject = principal.GetSubject();

            Guid userId = await userService.GetOrCreateUserIdAsync(subject, context.RequestAborted);

            Claim userIdClaim = new Claim(
                CustomClaimTypes.UserId,
                userId.ToString(),
                ClaimValueTypes.String,
                CustomClaimTypes.LocalIssuer);

            identity.AddClaim(userIdClaim);
        }

        await _next(context);
    }
}
