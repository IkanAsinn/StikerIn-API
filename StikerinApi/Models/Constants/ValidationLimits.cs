namespace StikerinApi.Models.Constants;

/// <summary>
/// Limits used by DataAnnotation attributes on payloads and by service validation.
/// </summary>
public static class ValidationLimits
{
    public const int PackNameMaxLength = 128;
    public const int PackAuthorMaxLength = 128;

    /// <summary>
    /// WhatsApp accepts at most 30 stickers in a pack.
    /// </summary>
    public const int MaxStickersPerPack = 30;

    /// <summary>
    /// WhatsApp accepts at most 3 emojis per sticker.
    /// </summary>
    public const int MaxEmojisPerSticker = 3;

    /// <summary>
    /// One emoji can be several UTF-16 code units (skin tones, ZWJ sequences).
    /// </summary>
    public const int EmojiMaxLength = 32;

    public const int LayersMaxJsonLength = 65536;
    public const int EffectMaxJsonLength = 4096;
}
