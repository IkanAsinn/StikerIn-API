using System.Text.Json;

namespace StikerinApi.Models.Responses.Packs;

public class StickerResponse
{
    public Guid Id { get; set; }

    public int Order { get; set; }

    public IReadOnlyList<string> Emojis { get; set; } = new List<string>();

    public bool KeepBackground { get; set; }

    public string SourceKind { get; set; } = string.Empty;

    public Guid? SourceFileId { get; set; }

    public Guid? MaskFileId { get; set; }

    public int? TrimStartMs { get; set; }

    public int? TrimEndMs { get; set; }

    public JsonElement? SourceOptions { get; set; }

    public JsonElement? Effect { get; set; }

    public JsonElement Layers { get; set; }

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
