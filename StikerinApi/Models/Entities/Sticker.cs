namespace StikerinApi.Models.Entities;

/// <summary>
/// Maps to the public.stickers table. The id is generated on the phone (UUIDv7).
/// Effect and Layers hold JSON documents (jsonb columns) written by the app; the API stores them as they are.
/// </summary>
public class Sticker : AuditableEntity
{
    public Guid Id { get; set; }

    public Guid PackId { get; set; }

    /// <summary>
    /// Position in the pack, starting at 0.
    /// </summary>
    public int Ord { get; set; }

    public string[] Emojis { get; set; } = Array.Empty<string>();

    public bool KeepBackground { get; set; }

    /// <summary>
    /// One of StickerSourceKinds: image, gif or video.
    /// </summary>
    public string SourceKind { get; set; } = string.Empty;

    public Guid? SourceFileId { get; set; }

    public Guid? MaskFileId { get; set; }

    public int? TrimStartMs { get; set; }

    public int? TrimEndMs { get; set; }

    public string? SourceOptions { get; set; }

    public string? Effect { get; set; }

    public string Layers { get; set; } = string.Empty;
}
