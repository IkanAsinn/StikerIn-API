using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Payloads.Auth;
using StikerinApi.Models.Responses.Auth;
using StikerinApi.Models.Responses.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

[Route("api/v1/auth")]
public class AuthController : BaseController
{
    private readonly IIdentityService _identityService;

    public AuthController(IIdentityService identityService, ILogger<AuthController> logger)
        : base(logger)
    {
        _identityService = identityService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterPayload payload)
    {
        try
        {
            UserResponse user = await _identityService.RegisterAsync(payload);

            return CreatedResponse(user, ResponseMessages.Auth.Registered);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginPayload payload)
    {
        try
        {
            AuthResponse authResponse = await _identityService.LoginAsync(payload);

            return OkResponse(authResponse, ResponseMessages.Auth.LoggedIn);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpGet("me")]
    [Authorize(Roles = Roles.AdminOrUser)]
    public async Task<IActionResult> GetCurrentUser()
    {
        try
        {
            Guid userId = User.GetUserId();

            UserResponse user = await _identityService.GetUserByIdAsync(userId);

            return OkResponse(user, ResponseMessages.Auth.CurrentUserRetrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }
}
