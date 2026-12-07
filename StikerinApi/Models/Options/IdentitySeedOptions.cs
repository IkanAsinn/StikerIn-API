namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "IdentitySeed" section. Roles are always seeded; the admin user is only
/// seeded when both AdminEmail and AdminPassword are provided.
/// </summary>
public class IdentitySeedOptions
{
    public string AdminEmail { get; set; } = string.Empty;

    public string AdminPassword { get; set; } = string.Empty;
}
