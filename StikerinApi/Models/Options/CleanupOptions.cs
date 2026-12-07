using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Cleanup" section. Inject as IOptions&lt;CleanupOptions&gt;.
/// FileCleanupWorker removes abandoned uploads and files nothing points to, and gives their bytes back
/// to the quota. Deleted packs are never removed: they stay as sync tombstones.
/// </summary>
public class CleanupOptions
{
    public bool Enabled { get; set; } = true;

    [Range(1, 1440)]
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>
    /// A pending file (upload URL handed out, never confirmed) is removed after this many hours.
    /// </summary>
    [Range(1, 720)]
    public int PendingFileHours { get; set; } = 24;

    /// <summary>
    /// A confirmed file that no pack or sticker points to is removed after this many hours without use.
    /// Gives the phone time to save the pack after uploading its files.
    /// </summary>
    [Range(1, 720)]
    public int UnreferencedFileHours { get; set; } = 24;

    /// <summary>
    /// Files handled per run at most; the rest waits for the next run.
    /// </summary>
    [Range(1, 10000)]
    public int BatchSize { get; set; } = 500;
}
