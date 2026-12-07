namespace StikerinApi.Models.Constants;

/// <summary>
/// Properties of a layer object (in stickers.layers) that hold file ids. The API reads only these;
/// the rest of a layer is stored as the app sends it.
/// </summary>
public static class LayerJsonProperties
{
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
