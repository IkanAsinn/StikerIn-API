namespace StikerinApi.Models.Responses.Files;

/// <summary>
/// Where to upload a file. When AlreadyUploaded is true the file is confirmed already and UploadUrl is null:
/// use File.Id directly.
/// </summary>
public class FileUploadResponse
{
    public FileResponse File { get; set; } = new FileResponse();

    public bool AlreadyUploaded { get; set; }

    /// <summary>
    /// Send the raw bytes with HTTP PUT to this URL, then call POST /api/v1/files/{id}/confirm.
    /// </summary>
    public string? UploadUrl { get; set; }

    public DateTime? UtcUploadUrlExpiryDate { get; set; }
}
