namespace StikerinApi.Models.Responses.Users;

public class UserResponse
{
    public Guid Id { get; set; }

    public IReadOnlyList<string> Roles { get; set; } = new List<string>();

    public long QuotaBytes { get; set; }

    public long UsedBytes { get; set; }

    public long RemainingBytes { get; set; }

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
