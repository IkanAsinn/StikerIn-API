namespace StikerinApi.Interfaces.Services;

/// <summary>
/// Object storage (SeaweedFS through its S3 API). Keys are full object keys inside the configured bucket.
/// </summary>
public interface IFileStorageService
{
    /// <summary>
    /// A URL a phone can PUT exactly sizeBytes bytes to, signed for the public endpoint.
    /// </summary>
    Task<string> GetUploadUrlAsync(string objectKey, long sizeBytes, DateTime utcExpiryDate);

    /// <summary>
    /// A URL a phone can GET the bytes from, signed for the public endpoint.
    /// </summary>
    Task<string> GetDownloadUrlAsync(string objectKey, DateTime utcExpiryDate);

    /// <summary>
    /// The object's size in bytes, or null when it does not exist.
    /// </summary>
    Task<long?> GetObjectSizeAsync(string objectKey, CancellationToken cancellationToken);

    /// <summary>
    /// Copies an object inside the bucket, replacing the destination if it exists.
    /// </summary>
    Task CopyObjectAsync(string sourceObjectKey, string destinationObjectKey, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the object. Deleting a missing object succeeds.
    /// </summary>
    Task DeleteObjectAsync(string objectKey, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every object whose key starts with the prefix. Returns how many were deleted.
    /// </summary>
    Task<int> DeleteObjectsByPrefixAsync(string prefix, CancellationToken cancellationToken);
}
