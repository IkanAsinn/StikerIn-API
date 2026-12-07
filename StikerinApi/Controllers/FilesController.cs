using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Payloads.Files;
using StikerinApi.Models.Responses.Files;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

/// <summary>
/// File uploads and downloads. The bytes never pass through the API: the phone sends them straight to
/// SeaweedFS with the presigned URLs returned here.
/// </summary>
[Route("api/v1/files")]
[Authorize(Roles = Roles.AdminOrUser)]
public class FilesController : BaseController
{
    private readonly IFileService _fileService;

    public FilesController(IFileService fileService, ILogger<FilesController> logger)
        : base(logger)
    {
        _fileService = fileService;
    }

    /// <summary>
    /// Step 1: register a file and get a presigned PUT URL (or AlreadyUploaded when the same bytes exist).
    /// </summary>
    [HttpPost("upload-url")]
    public async Task<IActionResult> CreateUpload([FromBody] CreateFileUploadPayload payload, CancellationToken cancellationToken)
    {
        try
        {
            FileUploadResponse upload = await _fileService.CreateUploadAsync(payload, User.GetUserId(), cancellationToken);

            return OkResponse(upload, ResponseMessages.Files.UploadCreated);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    /// <summary>
    /// Step 2, after the PUT: the server checks the object and counts it in the quota.
    /// </summary>
    [HttpPost("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            FileResponse file = await _fileService.ConfirmAsync(id, User.GetUserId(), cancellationToken);

            return OkResponse(file, ResponseMessages.Files.Confirmed);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    /// <summary>
    /// A presigned GET URL for a confirmed file, used when restoring on a new phone.
    /// </summary>
    [HttpGet("{id:guid}/download-url")]
    public async Task<IActionResult> CreateDownload(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            FileDownloadResponse download = await _fileService.CreateDownloadAsync(id, User.GetUserId(), cancellationToken);

            return OkResponse(download, ResponseMessages.Files.DownloadCreated);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }
}
