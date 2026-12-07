namespace StikerinApi.Models.Constants;

/// <summary>
/// Allowed values of a sticker's source kind (stickers.source_kind).
/// </summary>
public static class StickerSourceKinds
{
    public const string Image = "image";
    public const string Gif = "gif";
    public const string Video = "video";

    public static readonly IReadOnlyList<string> All = new List<string>
    {
        Image,
        Gif,
        Video
    };
}
