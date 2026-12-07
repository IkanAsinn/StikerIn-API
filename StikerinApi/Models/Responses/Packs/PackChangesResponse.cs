namespace StikerinApi.Models.Responses.Packs;

/// <summary>
/// Result of a sync: the packs changed since the given cursor, and the cursor to send as "since" next time.
/// </summary>
public class PackChangesResponse
{
    public IReadOnlyList<PackResponse> Packs { get; set; } = new List<PackResponse>();

    /// <summary>
    /// Opaque cursor to pass as "since" on the next sync. Store it as it is; never build one on the phone.
    /// </summary>
    public string NextSince { get; set; } = string.Empty;
}
