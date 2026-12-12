using RestaurantCarol.Shared.DTOs.Auth;

namespace RestaurantCarol.Client.Services;

public interface IAuthHttpClient
{
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<UserDto?> GetCurrentUserAsync();
    /// <summary>The reCAPTCHA configuration, or null if the server is not responding.</summary>
    Task<CaptchaConfigDto?> GetCaptchaConfigAsync();
    Task LogoutAsync();
}
