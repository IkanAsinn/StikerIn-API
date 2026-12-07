using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Sync" section. Inject as IOptions&lt;SyncOptions&gt;.
/// </summary>
public class SyncOptions
{
    /// <summary>
    /// The sync cursor returned to the phone is moved back by this many seconds, so a change that was
    /// still being saved while the phone read never falls between two syncs. The phone may see some packs
    /// twice; it compares versions and skips them.
    /// </summary>
    [Range(0, 3600)]
    public int CursorOverlapSeconds { get; set; } = 60;
}
