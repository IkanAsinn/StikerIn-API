namespace StikerinApi.Models.Responses.Files;

public class FileResponse
{
    public Guid Id { get; set; }

    public string Kind { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public string Sha256 { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
