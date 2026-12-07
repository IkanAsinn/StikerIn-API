using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Jwt" section. Inject as IOptions&lt;JwtOptions&gt;.
/// </summary>
public class JwtOptions
{
    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// HMAC SHA-256 signing key. Must be at least 32 characters. Keep it in user secrets or environment variables.
    /// </summary>
    [Required]
    [MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenExpirationMinutes { get; set; } = 60;
}
