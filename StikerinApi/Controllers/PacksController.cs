using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Payloads.Packs;
using StikerinApi.Models.Responses.Packs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

/// <summary>
/// Backup and sync of the signed-in user's sticker packs.
/// </summary>
[Route("api/v1/packs")]
[Authorize(Roles = Roles.AdminOrUser)]
public class PacksController : BaseController
{
    private readonly IPackService _packService;

    public PacksController(IPackService packService, ILogger<PacksController> logger)
        : base(logger)
    {
        _packService = packService;
    }

    /// <summary>
    /// Packs changed since the given cursor (the nextSince of the previous sync), deleted ones included.
    /// Without since, or with a cursor the server does not know, every live pack is returned, for a first
    /// sync or a restore.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetChanges([FromQuery] string? since, CancellationToken cancellationToken)
    {
        try
        {
            PackChangesResponse changes = await _packService.GetChangesAsync(since, User.GetUserId(), cancellationToken);

            return OkResponse(changes, ResponseMessages.Packs.ChangesRetrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            PackResponse pack = await _packService.GetByIdAsync(id, User.GetUserId(), cancellationToken);

            return OkResponse(pack, ResponseMessages.Packs.RetrievedOne);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePackPayload payload, CancellationToken cancellationToken)
    {
        try
        {
            PackResponse pack = await _packService.CreateAsync(payload, User.GetUserId(), cancellationToken);

            return CreatedResponse(pack, ResponseMessages.Packs.Created);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePackPayload payload, CancellationToken cancellationToken)
    {
        try
        {
            PackResponse pack = await _packService.UpdateAsync(id, payload, User.GetUserId(), cancellationToken);

            return OkResponse(pack, ResponseMessages.Packs.Updated);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            PackResponse pack = await _packService.DeleteAsync(id, User.GetUserId(), cancellationToken);

            return OkResponse(pack, ResponseMessages.Packs.Deleted);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }
}
