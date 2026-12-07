using StikerinApi.Models.Responses.Users;

namespace StikerinApi.Models.Responses.Auth;

public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;

    public string TokenType { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    public UserResponse User { get; set; } = new UserResponse();
}
