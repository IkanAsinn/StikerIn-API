namespace StikerinApi.Models.Responses.Packs;

/// <summary>
/// Result of a sync: the packs changed since the given time, and the value to send as "since" next time.
/// </summary>
public class PackChangesResponse
{
    public IReadOnlyList<PackResponse> Packs { get; set; } = new List<PackResponse>();

    /// <summary>
    /// Server time to pass as "since" on the next sync. Never use the phone's clock for it.
    /// </summary>
    public DateTime NextSince { get; set; }
}
