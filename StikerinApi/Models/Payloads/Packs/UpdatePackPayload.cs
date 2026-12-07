using System.ComponentModel.DataAnnotations;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Packs;

/// <summary>
/// Replaces a pack and its whole sticker list. Stickers missing from the list are removed.
/// </summary>
public class UpdatePackPayload
{
    /// <summary>
    /// The server version the phone last saw. The update is refused with 409 when the server has moved on.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    [Range(1, int.MaxValue, ErrorMessage = ValidationMessages.Range)]
    public int? BaseVersion { get; set; }

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(ValidationLimits.PackNameMaxLength, MinimumLength = 1, ErrorMessage = ValidationMessages.LengthRange)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(ValidationLimits.PackAuthorMaxLength, MinimumLength = 1, ErrorMessage = ValidationMessages.LengthRange)]
    public string Author { get; set; } = string.Empty;

    public bool IsAnimated { get; set; }

    public Guid? TrayFileId { get; set; }

    [Required(ErrorMessage = ValidationMessages.Required)]
    [MaxLength(ValidationLimits.MaxStickersPerPack, ErrorMessage = ValidationMessages.MaxItems)]
    public List<SaveStickerPayload> Stickers { get; set; } = new List<SaveStickerPayload>();
}
