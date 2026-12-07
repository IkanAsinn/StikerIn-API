using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Auth" section. Inject as IOptions&lt;AuthOptions&gt;.
/// Access tokens are issued by Authentik; the API only validates them.
/// </summary>
public class AuthOptions
{
    /// <summary>
    /// The Authentik provider's issuer URL, e.g. https://auth.example.com/application/o/stikerin/.
    /// Signing keys are read from its OpenID Connect discovery document.
    /// </summary>
    [Required]
    [Url]
    public string Authority { get; set; } = string.Empty;

    /// <summary>
    /// Expected "aud" claim. Authentik sets it to the provider's client id.
    /// </summary>
    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Only turn off for a local Authentik served over plain HTTP.
    /// </summary>
    public bool RequireHttpsMetadata { get; set; } = true;
}
