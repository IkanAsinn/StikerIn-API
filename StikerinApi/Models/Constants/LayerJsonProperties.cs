namespace StikerinApi.Models.Constants;

/// <summary>
/// Properties of a layer object (in stickers.layers) that the API reads: its id and the file ids.
/// The rest of a layer is stored as the app sends it.
/// </summary>
public static class LayerJsonProperties
{
    /// <summary>
    /// The layer's own id: a UUIDv7, unique within its sticker.
    /// </summary>
    public const string Id = "id";

    public const string FileId = "fileId";
    public const string MaskFileId = "maskFileId";

    /// <summary>
    /// An imported font (.ttf/.otf) used by a text layer.
    /// </summary>
    public const string FontFileId = "fontFileId";

    public static readonly IReadOnlyList<string> FileIdProperties = new List<string>
    {
        FileId,
        MaskFileId,
        FontFileId
    };
}
