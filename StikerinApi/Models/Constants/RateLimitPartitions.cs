namespace StikerinApi.Models.Constants;

/// <summary>
/// Rate limit partition keys: one bucket per signed-in user, and one per IP address for everything else.
/// </summary>
public static class RateLimitPartitions
{
    /// <summary>{0} = the token's "sub" claim.</summary>
    public const string UserFormat = "user:{0}";

    /// <summary>{0} = the remote IP address.</summary>
    public const string IpFormat = "ip:{0}";

    public const string Unknown = "unknown";
}
