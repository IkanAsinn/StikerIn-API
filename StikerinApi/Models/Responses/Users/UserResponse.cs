namespace StikerinApi.Models.Responses.Users;

public class UserResponse
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public IReadOnlyList<string> Roles { get; set; } = new List<string>();

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
