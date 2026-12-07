namespace StikerinApi.Models.Responses.Packs;

public class PackResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public bool IsAnimated { get; set; }

    public Guid? TrayFileId { get; set; }

    public int Version { get; set; }

    /// <summary>
    /// Set for a deleted pack (a tombstone in sync results). Its sticker list is empty.
    /// </summary>
    public DateTime? UtcDeletedDate { get; set; }

    public IReadOnlyList<StickerResponse> Stickers { get; set; } = new List<StickerResponse>();

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
