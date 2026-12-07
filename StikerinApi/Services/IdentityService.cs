using System.Security.Claims;
using System.Text;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Mappers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Options;
using StikerinApi.Models.Payloads.Auth;
using StikerinApi.Models.Payloads.Users;
using StikerinApi.Models.Responses.Auth;
using StikerinApi.Models.Responses.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace StikerinApi.Services;

/// <summary>
/// The single place for identity logic: registration, login, JWT creation, user roles (RBAC) and seeding.
/// No other class may use UserManager, RoleManager or SignInManager.
/// </summary>
public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly JwtOptions _jwtOptions;
    private readonly IdentitySeedOptions _seedOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<IdentityService> _logger;

    public IdentityService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        SignInManager<ApplicationUser> signInManager,
        IOptions<JwtOptions> jwtOptions,
        IOptions<IdentitySeedOptions> seedOptions,
        TimeProvider timeProvider,
        ILogger<IdentityService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _signInManager = signInManager;
        _jwtOptions = jwtOptions.Value;
        _seedOptions = seedOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<UserResponse> RegisterAsync(RegisterPayload payload)
    {
        // The payload holds an email and a password, so none of it is logged.
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        ApplicationUser? existingUser = await _userManager.FindByEmailAsync(payload.Email);

        if (existingUser is not null)
        {
            throw new ConflictException(string.Format(ErrorMessages.Auth.EmailAlreadyRegistered, payload.Email));
        }

        // Self-registration: the new user is its own creator.
        ApplicationUser user = UserMapper.ToEntity(payload);
        user.Id = Guid.CreateVersion7();
        user.CreatedById = user.Id;
        user.UtcCreatedDate = GetUtcNow();

        IdentityResult createResult = await _userManager.CreateAsync(user, payload.Password);
        ThrowIfFailed(createResult, ErrorMessages.Auth.RegistrationFailed);

        IdentityResult roleResult = await _userManager.AddToRoleAsync(user, Roles.Default);
        ThrowIfFailed(roleResult, ErrorMessages.Users.RoleUpdateFailed);

        _logger.LogInformation("User {UserId} registered", user.Id);

        UserResponse response = await BuildUserResponseAsync(user);

        methodLog.LogSuccess();

        return response;
    }

    public async Task<AuthResponse> LoginAsync(LoginPayload payload)
    {
        // The payload holds an email and a password, so none of it is logged.
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        ApplicationUser? user = await _userManager.FindByEmailAsync(payload.Email);

        if (user is null)
        {
            _logger.LogWarning("Failed login attempt for {Email}", payload.Email);
            throw new UnauthorizedException(ErrorMessages.Auth.InvalidCredentials);
        }

        methodLog.LogParameter(nameof(user.Id), user.Id);

        SignInResult signInResult = await _signInManager.CheckPasswordSignInAsync(
            user,
            payload.Password,
            lockoutOnFailure: true);

        if (signInResult.IsLockedOut)
        {
            throw new UnauthorizedException(ErrorMessages.Auth.AccountLocked);
        }

        if (!signInResult.Succeeded)
        {
            _logger.LogWarning("Failed login attempt for {Email}", payload.Email);
            throw new UnauthorizedException(ErrorMessages.Auth.InvalidCredentials);
        }

        IList<string> roles = await _userManager.GetRolesAsync(user);

        DateTime expiresAt = GetUtcNow().AddMinutes(_jwtOptions.AccessTokenExpirationMinutes);
        string accessToken = CreateAccessToken(user, roles, expiresAt);

        UserResponse userResponse = UserMapper.ToResponse(user, roles);

        _logger.LogInformation("User {UserId} logged in", user.Id);
        methodLog.LogSuccess();

        return UserMapper.ToAuthResponse(
            accessToken,
            JwtBearerDefaults.AuthenticationScheme,
            expiresAt,
            userResponse);
    }

    public async Task<UserResponse> GetUserByIdAsync(Guid userId)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);

        ApplicationUser user = await GetExistingUserAsync(userId);

        UserResponse response = await BuildUserResponseAsync(user);

        methodLog.LogSuccess();

        return response;
    }

    public async Task<IReadOnlyList<UserResponse>> GetUsersAsync()
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        List<ApplicationUser> users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(user => user.Email)
            .ToListAsync();

        methodLog.LogCount(nameof(users), users);

        List<UserResponse> responses = new List<UserResponse>();

        foreach (ApplicationUser user in users)
        {
            UserResponse response = await BuildUserResponseAsync(user);
            responses.Add(response);
        }

        methodLog.LogSuccess();

        return responses;
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync()
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        List<string> roleNames = await _roleManager.Roles
            .AsNoTracking()
            .OrderBy(role => role.Name)
            .Select(role => role.Name ?? string.Empty)
            .ToListAsync();

        methodLog.LogCount(nameof(roleNames), roleNames);
        methodLog.LogSuccess();

        return roleNames;
    }

    public async Task<UserResponse> AssignRoleAsync(Guid userId, AssignRolePayload payload, Guid currentUserId)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);
        methodLog.LogParameter(nameof(payload.RoleName), payload.RoleName);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        ApplicationUser user = await GetExistingUserAsync(userId);

        await EnsureRoleExistsAsync(payload.RoleName);

        bool alreadyInRole = await _userManager.IsInRoleAsync(user, payload.RoleName);

        if (alreadyInRole)
        {
            throw new ConflictException(string.Format(ErrorMessages.Users.RoleAlreadyAssigned, payload.RoleName));
        }

        // AddToRoleAsync saves the user, so the audit fields are persisted with it.
        SetUpdatedAudit(user, currentUserId);

        IdentityResult result = await _userManager.AddToRoleAsync(user, payload.RoleName);
        ThrowIfFailed(result, ErrorMessages.Users.RoleUpdateFailed);

        _logger.LogInformation("Role {RoleName} assigned to user {UserId}", payload.RoleName, user.Id);

        UserResponse response = await BuildUserResponseAsync(user);

        methodLog.LogSuccess();

        return response;
    }

    public async Task<UserResponse> RemoveRoleAsync(Guid userId, string roleName, Guid currentUserId)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);
        methodLog.LogParameter(nameof(roleName), roleName);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        ApplicationUser user = await GetExistingUserAsync(userId);

        await EnsureRoleExistsAsync(roleName);

        bool isInRole = await _userManager.IsInRoleAsync(user, roleName);

        if (!isInRole)
        {
            throw new BadRequestException(string.Format(ErrorMessages.Users.RoleNotAssigned, roleName));
        }

        // RemoveFromRoleAsync saves the user, so the audit fields are persisted with it.
        SetUpdatedAudit(user, currentUserId);

        IdentityResult result = await _userManager.RemoveFromRoleAsync(user, roleName);
        ThrowIfFailed(result, ErrorMessages.Users.RoleUpdateFailed);

        _logger.LogInformation("Role {RoleName} removed from user {UserId}", roleName, user.Id);

        UserResponse response = await BuildUserResponseAsync(user);

        methodLog.LogSuccess();

        return response;
    }

    public async Task SeedAsync()
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        await SeedRolesAsync();
        await SeedAdminUserAsync();

        methodLog.LogSuccess();
    }

    private async Task SeedRolesAsync()
    {
        foreach (string roleName in Roles.All)
        {
            bool roleExists = await _roleManager.RoleExistsAsync(roleName);

            if (roleExists)
            {
                continue;
            }

            ApplicationRole role = new ApplicationRole(roleName)
            {
                Id = Guid.CreateVersion7(),
                CreatedById = AuditConstants.SystemUserId,
                UtcCreatedDate = GetUtcNow()
            };

            IdentityResult result = await _roleManager.CreateAsync(role);
            ThrowIfFailed(result, string.Format(ErrorMessages.Users.RoleSeedFailed, roleName));

            _logger.LogInformation("Role {RoleName} created", roleName);
        }
    }

    private async Task SeedAdminUserAsync()
    {
        bool hasSeedCredentials =
            !string.IsNullOrWhiteSpace(_seedOptions.AdminEmail) &&
            !string.IsNullOrWhiteSpace(_seedOptions.AdminPassword);

        if (!hasSeedCredentials)
        {
            return;
        }

        ApplicationUser? existingAdmin = await _userManager.FindByEmailAsync(_seedOptions.AdminEmail);

        if (existingAdmin is not null)
        {
            return;
        }

        ApplicationUser admin = new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = _seedOptions.AdminEmail,
            Email = _seedOptions.AdminEmail,
            EmailConfirmed = true,
            FirstName = Roles.Admin,
            LastName = Roles.Admin,
            CreatedById = AuditConstants.SystemUserId,
            UtcCreatedDate = GetUtcNow()
        };

        IdentityResult createResult = await _userManager.CreateAsync(admin, _seedOptions.AdminPassword);
        ThrowIfFailed(createResult, ErrorMessages.Users.AdminSeedFailed);

        IdentityResult roleResult = await _userManager.AddToRoleAsync(admin, Roles.Admin);
        ThrowIfFailed(roleResult, ErrorMessages.Users.AdminSeedFailed);

        _logger.LogInformation("Seed admin user {Email} created", admin.Email);
    }

    private string CreateAccessToken(ApplicationUser user, IEnumerable<string> roles, DateTime expiresAt)
    {
        List<Claim> claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new Claim(JwtRegisteredClaimNames.GivenName, user.FirstName),
            new Claim(JwtRegisteredClaimNames.FamilyName, user.LastName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString())
        };

        foreach (string role in roles)
        {
            claims.Add(new Claim(CustomClaimTypes.Role, role));
        }

        SymmetricSecurityKey signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SigningKey));
        SigningCredentials signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        DateTime issuedAt = GetUtcNow();

        SecurityTokenDescriptor tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _jwtOptions.Issuer,
            Audience = _jwtOptions.Audience,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = expiresAt,
            SigningCredentials = signingCredentials
        };

        JsonWebTokenHandler tokenHandler = new JsonWebTokenHandler();

        return tokenHandler.CreateToken(tokenDescriptor);
    }

    private async Task<ApplicationUser> GetExistingUserAsync(Guid userId)
    {
        ApplicationUser? user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Users.NotFound, userId));
        }

        return user;
    }

    private async Task EnsureRoleExistsAsync(string roleName)
    {
        bool roleExists = await _roleManager.RoleExistsAsync(roleName);

        if (!roleExists)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Users.RoleNotFound, roleName));
        }
    }

    private async Task<UserResponse> BuildUserResponseAsync(ApplicationUser user)
    {
        IList<string> roles = await _userManager.GetRolesAsync(user);

        return UserMapper.ToResponse(user, roles);
    }

    private static void ThrowIfFailed(IdentityResult result, string message)
    {
        if (result.Succeeded)
        {
            return;
        }

        List<string> errors = result.Errors
            .Select(error => error.Description)
            .ToList();

        throw new BadRequestException(message, errors);
    }

    private void SetUpdatedAudit(ApplicationUser user, Guid currentUserId)
    {
        user.UpdatedById = currentUserId;
        user.UtcUpdatedDate = GetUtcNow();
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
