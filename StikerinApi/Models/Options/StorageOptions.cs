using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Storage" section. Inject as IOptions&lt;StorageOptions&gt;.
/// SeaweedFS is reached through its S3 API.
/// </summary>
public class StorageOptions
{
    /// <summary>
    /// S3 endpoint as the API reaches it, e.g. http://seaweedfs:8333 inside the Docker network.
    /// </summary>
    [Required]
    [Url]
    public string ServiceUrl { get; set; } = string.Empty;

    /// <summary>
    /// S3 endpoint as phones reach it, e.g. https://s3.example.com. Presigned URLs are signed for this host.
    /// Leave it unset to use ServiceUrl. It is not in appsettings.json because [Url] rejects an empty string.
    /// </summary>
    [Url]
    public string? PublicServiceUrl { get; set; }

    [Required]
    public string BucketName { get; set; } = string.Empty;

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>
    /// SeaweedFS ignores the region, but S3 signatures need one.
    /// </summary>
    [Required]
    public string Region { get; set; } = "us-east-1";

    [Range(1, 60)]
    public int PresignedUrlExpiryMinutes { get; set; } = 15;
}
