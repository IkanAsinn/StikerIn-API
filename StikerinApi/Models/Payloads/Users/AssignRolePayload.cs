using System.ComponentModel.DataAnnotations;
using StikerinApi.Models.Constants;

namespace StikerinApi.Models.Payloads.Users;

public class AssignRolePayload
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    public string RoleName { get; set; } = string.Empty;
}
