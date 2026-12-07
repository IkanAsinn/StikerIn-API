using StikerinApi.Models.Entities;
using StikerinApi.Models.Responses.Users;

namespace StikerinApi.Mappers;

/// <summary>
/// Pure property mapping for users. No business logic here.
/// </summary>
public static class UserMapper
{
    public static UserResponse ToResponse(User user, IEnumerable<string> roles)
    {
        UserResponse response = new UserResponse
        {
            Id = user.Id,
            Roles = roles.ToList(),
            QuotaBytes = user.QuotaBytes,
            UsedBytes = user.UsedBytes,
            CreatedById = user.CreatedById,
            UtcCreatedDate = user.UtcCreatedDate,
            UpdatedById = user.UpdatedById,
            UtcUpdatedDate = user.UtcUpdatedDate
        };

        return response;
    }
}
