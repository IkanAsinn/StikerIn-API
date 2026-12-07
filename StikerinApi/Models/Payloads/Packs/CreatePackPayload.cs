using System.ComponentModel.DataAnnotations;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Packs;

/// <summary>
/// Backs up a pack that the server does not have yet.
/// </summary>
public class CreatePackPayload
{
    /// <summary>
    /// Generated on the phone. Must be a UUIDv7.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public Guid Id { get; set; }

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
