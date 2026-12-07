namespace StikerinApi.Models.Constants;

/// <summary>
/// Claim types that are not covered by JwtRegisteredClaimNames.
/// </summary>
public static class CustomClaimTypes
{
    /// <summary>
    /// Role list written into the access token by the "stikerin-roles" scope mapping in Authentik.
    /// </summary>
    public const string Roles = "roles";

    /// <summary>
    /// Local user id (public.users.id). Added to the principal by CurrentUserMiddleware;
    /// it never comes from the token.
    /// </summary>
    public const string UserId = "stikerin_user_id";

    /// <summary>
    /// Issuer recorded on claims the API adds itself.
    /// </summary>
    public const string LocalIssuer = "StikerinApi";
}
