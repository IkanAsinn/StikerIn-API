using System.ComponentModel.DataAnnotations;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Products;

public class UpdateProductPayload
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(
        ValidationLimits.ProductNameMaxLength,
        MinimumLength = ValidationLimits.ProductNameMinLength,
        ErrorMessage = ValidationMessages.LengthRange)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(ValidationLimits.ProductDescriptionMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    public string? Description { get; set; }

    [Range(
        typeof(decimal),
        ValidationLimits.MinimumPrice,
        ValidationLimits.MaximumPrice,
        ErrorMessage = ValidationMessages.Range)]
    public decimal Price { get; set; }
}
