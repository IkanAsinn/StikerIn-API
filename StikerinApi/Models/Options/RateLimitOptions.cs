using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "RateLimit" section. Inject as IOptions&lt;RateLimitOptions&gt;.
/// A fixed window per signed-in user (per IP address for anonymous requests).
/// </summary>
public class RateLimitOptions
{
    [Range(1, 100000)]
    public int PermitLimit { get; set; } = 300;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}
