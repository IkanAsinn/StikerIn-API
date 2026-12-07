using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Payloads.Users;
using StikerinApi.Models.Responses.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

/// <summary>
/// User and role management (RBAC). Admin only.
/// </summary>
[Route("api/v1/users")]
[Authorize(Roles = Roles.Admin)]
public class UsersController : BaseController
{
    private readonly IIdentityService _identityService;

    public UsersController(IIdentityService identityService, ILogger<UsersController> logger)
        : base(logger)
    {
        _identityService = identityService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            IReadOnlyList<UserResponse> users = await _identityService.GetUsersAsync();

            return OkResponse(users, ResponseMessages.Users.Retrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        try
        {
            UserResponse user = await _identityService.GetUserByIdAsync(id);

            return OkResponse(user, ResponseMessages.Users.Retrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles()
    {
        try
        {
            IReadOnlyList<string> roles = await _identityService.GetRolesAsync();

            return OkResponse(roles, ResponseMessages.Users.RolesRetrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpPost("{id:guid}/roles")]
    public async Task<IActionResult> AssignRole(Guid id, [FromBody] AssignRolePayload payload)
    {
        try
        {
            UserResponse user = await _identityService.AssignRoleAsync(id, payload, User.GetUserId());

            return OkResponse(user, ResponseMessages.Users.RoleAssigned);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpDelete("{id:guid}/roles/{roleName}")]
    public async Task<IActionResult> RemoveRole(Guid id, string roleName)
    {
        try
        {
            UserResponse user = await _identityService.RemoveRoleAsync(id, roleName, User.GetUserId());

            return OkResponse(user, ResponseMessages.Users.RoleRemoved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }
}
