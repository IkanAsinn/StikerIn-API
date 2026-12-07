namespace StikerinApi.Models.Responses.Files;

public class FileDownloadResponse
{
    public FileResponse File { get; set; } = new FileResponse();

    /// <summary>
    /// Fetch the bytes with HTTP GET before the expiry date.
    /// </summary>
    public string DownloadUrl { get; set; } = string.Empty;

    public DateTime UtcDownloadUrlExpiryDate { get; set; }
}
