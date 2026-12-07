using System.ComponentModel.DataAnnotations;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Auth;

public class RegisterPayload
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [EmailAddress(ErrorMessage = ValidationMessages.InvalidEmail)]
    [MaxLength(ValidationLimits.EmailMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Password complexity is enforced by ASP.NET Core Identity password options.
    /// </summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [MaxLength(ValidationLimits.PersonNameMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [MaxLength(ValidationLimits.PersonNameMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    public string LastName { get; set; } = string.Empty;
}
