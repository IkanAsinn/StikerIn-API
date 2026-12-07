using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Responses.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

[Route("api/v1/users")]
[Authorize(Roles = Roles.AdminOrUser)]
public class UsersController : BaseController
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService, ILogger<UsersController> logger)
        : base(logger)
    {
        _userService = userService;
    }

    /// <summary>
    /// The signed-in user's profile and remaining backup quota.
    /// </summary>
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        try
        {
            UserResponse user = await _userService.GetCurrentUserAsync(User.GetSubject(), User.GetRoles(), cancellationToken);

            return OkResponse(user, ResponseMessages.Users.CurrentUserRetrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    /// <summary>
    /// Deletes the signed-in user's backup: packs, stickers and all files. Cannot be undone.
    /// </summary>
    [HttpDelete("me")]
    public async Task<IActionResult> DeleteCurrentUser(CancellationToken cancellationToken)
    {
        try
        {
            await _userService.DeleteCurrentUserAsync(User.GetUserId(), cancellationToken);

            return OkResponse(ResponseMessages.Users.CurrentUserDeleted);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }
}
