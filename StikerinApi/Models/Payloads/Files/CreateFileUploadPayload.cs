using System.ComponentModel.DataAnnotations;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Files;

/// <summary>
/// Asks for a presigned URL to upload one file.
/// </summary>
public class CreateFileUploadPayload
{
    /// <summary>
    /// source, mask, layer_image, font or tray.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public string Kind { get; set; } = string.Empty;

    [Range(1, long.MaxValue, ErrorMessage = ValidationMessages.Range)]
    public long SizeBytes { get; set; }

    /// <summary>
    /// SHA-256 of the file's bytes, as hex. When the user already has a confirmed file with these bytes,
    /// no upload is needed.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    [RegularExpression(ValidationPatterns.Sha256Hex, ErrorMessage = ValidationMessages.Sha256Hex)]
    public string Sha256 { get; set; } = string.Empty;
}
