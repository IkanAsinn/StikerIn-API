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

    /// <summary>
    /// The file id properties of a layer, with the file kind whose size limit applies to each.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> FileKindsByFileIdProperty = new Dictionary<string, string>
    {
        { FileId, FileKinds.LayerImage },
        { MaskFileId, FileKinds.Mask },
        { FontFileId, FileKinds.Font }
    };
}
