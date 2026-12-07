using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Mappers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Options;
using StikerinApi.Models.Responses.Users;
using Microsoft.Extensions.Options;

namespace StikerinApi.Services;

/// <summary>
/// User business logic: first sign-in provisioning, default quota and the current user's profile.
/// </summary>
public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly QuotaOptions _quotaOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUserRepository userRepository,
        IOptions<QuotaOptions> quotaOptions,
        TimeProvider timeProvider,
        ILogger<UserService> logger)
    {
        _userRepository = userRepository;
        _quotaOptions = quotaOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<Guid> GetOrCreateUserIdAsync(string subject, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        User user = await GetOrCreateUserAsync(subject, cancellationToken);

        methodLog.LogParameter(nameof(user.Id), user.Id);
        methodLog.LogSuccess();

        return user.Id;
    }

    public async Task<UserResponse> GetCurrentUserAsync(string subject, IEnumerable<string> roles, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        User? user = await _userRepository.GetBySubjectAsync(subject, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException(ErrorMessages.InvalidUserClaim);
        }

        UserResponse response = UserMapper.ToResponse(user, roles);
        response.RemainingBytes = Math.Max(0, user.QuotaBytes - user.UsedBytes);

        methodLog.LogParameter(nameof(user.Id), user.Id);
        methodLog.LogSuccess();

        return response;
    }

    private async Task<User> GetOrCreateUserAsync(string subject, CancellationToken cancellationToken)
    {
        User? existingUser = await _userRepository.GetBySubjectAsync(subject, cancellationToken);

        if (existingUser is not null)
        {
            return existingUser;
        }

        Guid newUserId = Guid.CreateVersion7();

        // The user creates their own row on first sign-in, so they are also its creator.
        User newUser = new User
        {
            Id = newUserId,
            Subject = subject,
            QuotaBytes = _quotaOptions.DefaultQuotaBytes,
            CreatedById = newUserId,
            UtcCreatedDate = _timeProvider.GetUtcNow().UtcDateTime
        };

        User storedUser = await _userRepository.CreateIfMissingAsync(newUser, cancellationToken);

        if (storedUser.Id == newUserId)
        {
            _logger.LogInformation("User {UserId} created on first sign-in", storedUser.Id);
        }

        return storedUser;
    }
}
