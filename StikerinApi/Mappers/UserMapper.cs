using StikerinApi.Models.Entities;
using StikerinApi.Models.Payloads.Auth;
using StikerinApi.Models.Responses.Auth;
using StikerinApi.Models.Responses.Users;

namespace StikerinApi.Mappers;

/// <summary>
/// Pure property mapping for identity users. No business logic here.
/// </summary>
public static class UserMapper
{
    public static ApplicationUser ToEntity(RegisterPayload payload)
    {
        // Identity requires a UserName; the email is used as the user name.
        ApplicationUser user = new ApplicationUser
        {
            UserName = payload.Email,
            Email = payload.Email,
            FirstName = payload.FirstName,
            LastName = payload.LastName
        };

        return user;
    }

    public static UserResponse ToResponse(ApplicationUser user, IEnumerable<string> roles)
    {
        UserResponse response = new UserResponse
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Roles = roles.ToList(),
            CreatedById = user.CreatedById,
            UtcCreatedDate = user.UtcCreatedDate,
            UpdatedById = user.UpdatedById,
            UtcUpdatedDate = user.UtcUpdatedDate
        };

        return response;
    }

    public static AuthResponse ToAuthResponse(string accessToken, string tokenType, DateTime expiresAt, UserResponse user)
    {
        AuthResponse response = new AuthResponse
        {
            AccessToken = accessToken,
            TokenType = tokenType,
            ExpiresAt = expiresAt,
            User = user
        };

        return response;
    }
}
