namespace StikerinApi.Models.Constants;

/// <summary>
/// Validation error messages. For DataAnnotations, {0} is the property name and {1} and {2} are the
/// attribute arguments. Messages used by services say which value is wrong in their own placeholders.
/// </summary>
public static class ValidationMessages
{
    public const string Required = "{0} is required.";
    public const string MaxLength = "{0} must not exceed {1} characters.";
    public const string MaxItems = "{0} must not contain more than {1} items.";
    public const string LengthRange = "{0} must be between {2} and {1} characters.";
    public const string Range = "{0} must be between {1} and {2}.";
    public const string Sha256Hex = "{0} must be a SHA-256 hash written as 64 hexadecimal characters.";

    public static class Files
    {
        public const string KindInvalid = "Kind must be source, mask, layer_image, font or tray.";
        public const string TooLarge = "A {0} file must not exceed {1} bytes.";
    }

    public static class Packs
    {
        public const string IdNotUuidV7 = "Pack id must be a UUIDv7.";
        public const string StickerIdNotUuidV7 = "Sticker {0}: id must be a UUIDv7.";
        public const string StickerIdDuplicated = "Sticker {0}: id '{1}' is used more than once.";
        public const string SourceKindInvalid = "Sticker {0}: sourceKind must be image, gif or video.";
        public const string SourceKindMismatch = "Sticker {0}: an animated pack only takes gif or video stickers, and a static pack only image stickers.";
        public const string TrimNotAllowed = "Sticker {0}: trimStartMs and trimEndMs are only allowed for gif and video stickers.";
        public const string TrimRequired = "Sticker {0}: trimStartMs and trimEndMs are required for gif and video stickers.";
        public const string TrimInvalid = "Sticker {0}: trimEndMs must be greater than trimStartMs.";
        public const string EmojiInvalid = "Sticker {0}: every emoji must be non-empty and at most {1} characters.";
        public const string LayersNotArray = "Sticker {0}: layers must be a JSON array.";
        public const string LayersTooLarge = "Sticker {0}: layers must not exceed {1} characters of JSON.";
        public const string LayerNotObject = "Sticker {0}: layer {1} must be a JSON object.";
        public const string LayerIdNotUuidV7 = "Sticker {0}: layer {1} must have an id that is a UUIDv7.";
        public const string LayerIdDuplicated = "Sticker {0}: layer {1} id '{2}' is used more than once.";
        public const string EffectNotObject = "Sticker {0}: effect must be a JSON object or null.";
        public const string SourceOptionsNotObject = "Sticker {0}: sourceOptions must be a JSON object or null.";
        public const string SourceOptionsTooLarge = "Sticker {0}: sourceOptions must not exceed {1} characters of JSON.";
        public const string EffectTooLarge = "Sticker {0}: effect must not exceed {1} characters of JSON.";
        public const string FileNotAvailable = "File '{0}' does not exist or has not been confirmed yet.";
        public const string FileTooLargeForUse = "File '{0}' has {1} bytes, more than the {2} bytes allowed where the pack uses it.";
    }
}
