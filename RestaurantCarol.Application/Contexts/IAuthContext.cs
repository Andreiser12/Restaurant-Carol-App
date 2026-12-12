using RestaurantCarol.Shared.DTOs.Auth;

namespace RestaurantCarol.Application.Contexts;

/// <summary>Login, registration and the current user (an interface, so the controller can be tested with a fake).</summary>
public interface IAuthContext
{
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<UserDto?> GetUserByIdAsync(int userId);
}
