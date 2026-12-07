namespace StikerinApi.Models.Constants;

/// <summary>
/// Allowed values of files.kind: what the file is used for in the app.
/// </summary>
public static class FileKinds
{
    /// <summary>The original photo, GIF or video of a sticker.</summary>
    public const string Source = "source";

    /// <summary>The background removal mask of a sticker or of an image layer.</summary>
    public const string Mask = "mask";

    /// <summary>An extra picture placed on a sticker as a layer.</summary>
    public const string LayerImage = "layer_image";

    /// <summary>An imported .ttf/.otf font.</summary>
    public const string Font = "font";

    /// <summary>The pack's 96×96 tray icon.</summary>
    public const string Tray = "tray";

    public static readonly IReadOnlyList<string> All = new List<string>
    {
        Source,
        Mask,
        LayerImage,
        Font,
        Tray
    };
}
