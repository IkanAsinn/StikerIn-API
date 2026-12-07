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
    private readonly IFileStorageService _fileStorageService;
    private readonly QuotaOptions _quotaOptions;
    private readonly StorageOptions _storageOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUserRepository userRepository,
        IFileStorageService fileStorageService,
        IOptions<QuotaOptions> quotaOptions,
        IOptions<StorageOptions> storageOptions,
        TimeProvider timeProvider,
        ILogger<UserService> logger)
    {
        _userRepository = userRepository;
        _fileStorageService = fileStorageService;
        _quotaOptions = quotaOptions.Value;
        _storageOptions = storageOptions.Value;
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

    public async Task DeleteCurrentUserAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        List<string> objectKeyPrefixes = new List<string>
        {
            string.Format(StorageConstants.UserObjectKeyPrefixFormat, currentUserId),
            string.Format(StorageConstants.UserUploadKeyPrefixFormat, currentUserId)
        };

        // Upload URLs handed out before the delete keep working until they expire, so the prefixes are
        // swept again after that, with the URL lifetime again as margin. The sweep is queued in the same
        // transaction that deletes the rows (packs, stickers and files go with the user through ON DELETE
        // CASCADE), so it cannot be lost.
        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        DateTime utcSweepDate = utcNow.AddMinutes(2 * _storageOptions.PresignedUrlExpiryMinutes);

        int deletedUsers = await _userRepository.DeleteAsync(currentUserId, objectKeyPrefixes, utcSweepDate, utcNow, cancellationToken);

        if (deletedUsers == 0)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Users.NotFound, currentUserId));
        }

        // Delete the objects right away too. The account is already gone, so neither the phone hanging up
        // (hence no cancellation token) nor a storage failure may stop this or turn into an error for the
        // phone: whatever is left is removed by the queued sweep.
        foreach (string objectKeyPrefix in objectKeyPrefixes)
        {
            try
            {
                int deletedObjects = await _fileStorageService.DeleteObjectsByPrefixAsync(objectKeyPrefix, CancellationToken.None);
                methodLog.LogParameter(nameof(deletedObjects), deletedObjects);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Objects of deleted user {UserId} could not all be removed yet; the queued sweep retries", currentUserId);
            }
        }

        _logger.LogInformation("User {UserId} deleted their account", currentUserId);
        methodLog.LogSuccess();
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
