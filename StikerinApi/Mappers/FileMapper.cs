using StikerinApi.Models.Entities;
using StikerinApi.Models.Payloads.Files;
using StikerinApi.Models.Responses.Files;

namespace StikerinApi.Mappers;

/// <summary>
/// Pure property mapping for files. No business logic here.
/// </summary>
public static class FileMapper
{
    public static StoredFile ToEntity(CreateFileUploadPayload payload)
    {
        StoredFile file = new StoredFile
        {
            Kind = payload.Kind,
            SizeBytes = payload.SizeBytes,
            Sha256 = payload.Sha256
        };

        return file;
    }

    public static FileResponse ToResponse(StoredFile file)
    {
        FileResponse response = new FileResponse
        {
            Id = file.Id,
            Kind = file.Kind,
            SizeBytes = file.SizeBytes,
            Sha256 = file.Sha256,
            Status = file.Status,
            CreatedById = file.CreatedById,
            UtcCreatedDate = file.UtcCreatedDate,
            UpdatedById = file.UpdatedById,
            UtcUpdatedDate = file.UtcUpdatedDate
        };

        return response;
    }

    public static FileUploadResponse ToUploadResponse(StoredFile file, bool alreadyUploaded, string? uploadUrl, DateTime? utcUploadUrlExpiryDate)
    {
        FileUploadResponse response = new FileUploadResponse
        {
            File = ToResponse(file),
            AlreadyUploaded = alreadyUploaded,
            UploadUrl = uploadUrl,
            UtcUploadUrlExpiryDate = utcUploadUrlExpiryDate
        };

        return response;
    }

    public static FileDownloadResponse ToDownloadResponse(StoredFile file, string downloadUrl, DateTime utcDownloadUrlExpiryDate)
    {
        FileDownloadResponse response = new FileDownloadResponse
        {
            File = ToResponse(file),
            DownloadUrl = downloadUrl,
            UtcDownloadUrlExpiryDate = utcDownloadUrlExpiryDate
        };

        return response;
    }
}
