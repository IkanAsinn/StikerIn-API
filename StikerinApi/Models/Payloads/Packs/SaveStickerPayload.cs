using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Packs;

/// <summary>
/// One sticker inside a pack payload. The position in the list is the sticker's order.
/// </summary>
public class SaveStickerPayload
{
    /// <summary>
    /// Generated on the phone. Must be a UUIDv7 and unique; a sticker moved to another pack gets a new id.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public Guid Id { get; set; }

    [Required(ErrorMessage = ValidationMessages.Required)]
    [MaxLength(ValidationLimits.MaxEmojisPerSticker, ErrorMessage = ValidationMessages.MaxItems)]
    public List<string> Emojis { get; set; } = new List<string>();

    public bool KeepBackground { get; set; }

    /// <summary>
    /// image, gif or video.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public string SourceKind { get; set; } = string.Empty;

    /// <summary>
    /// The confirmed source file (photo, GIF or video). Upload it before saving the pack.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public Guid? SourceFileId { get; set; }

    public Guid? MaskFileId { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = ValidationMessages.Range)]
    public int? TrimStartMs { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = ValidationMessages.Range)]
    public int? TrimEndMs { get; set; }

    /// <summary>
    /// How the app reads the source (e.g. fps and crop of a GIF or video) as a JSON object, or null. Stored as it is.
    /// </summary>
    public JsonElement? SourceOptions { get; set; }

    /// <summary>
    /// QualityEffect as a JSON object, or null for the original quality. Stored as it is.
    /// </summary>
    public JsonElement? Effect { get; set; }

    /// <summary>
    /// Text and image layers as a JSON array. Stored as it is. Missing means no layers.
    /// </summary>
    public JsonElement? Layers { get; set; }
}
