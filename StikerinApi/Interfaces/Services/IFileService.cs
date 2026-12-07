using StikerinApi.Models.Payloads.Files;
using StikerinApi.Models.Responses.Files;

namespace StikerinApi.Interfaces.Services;

/// <summary>
/// File uploads and downloads through presigned URLs, deduplication by sha256 and the storage quota.
/// currentUserId is the local user id (User.GetUserId()); only that user's files are visible.
/// </summary>
public interface IFileService
{
    /// <summary>
    /// Registers a file and returns a presigned PUT URL, or AlreadyUploaded = true when the user already
    /// has a confirmed file with the same sha256.
    /// </summary>
    Task<FileUploadResponse> CreateUploadAsync(CreateFileUploadPayload payload, Guid currentUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Checks that the object is in the bucket with the declared size, then counts it in the quota.
    /// Confirming a confirmed file succeeds and changes nothing.
    /// </summary>
    Task<FileResponse> ConfirmAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken);

    /// <summary>
    /// A presigned GET URL for a confirmed file, for restoring on a phone.
    /// </summary>
    Task<FileDownloadResponse> CreateDownloadAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken);
}
