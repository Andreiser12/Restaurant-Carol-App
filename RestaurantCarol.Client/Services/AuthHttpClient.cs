using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Client.Auth;
using RestaurantCarol.Shared.DTOs.Auth;

namespace RestaurantCarol.Client.Services;

public class AuthHttpClient : IAuthHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly CustomAuthStateProvider _authStateProvider;
    private readonly CartService? _cart;

    public AuthHttpClient(HttpClient httpClient, AuthenticationStateProvider authStateProvider, CartService? cart = null)
    {
        _httpClient = httpClient;
        _authStateProvider = (CustomAuthStateProvider)authStateProvider;
        _cart = cart;
    }

    public Task<AuthResponse> LoginAsync(LoginRequest request) =>
        SendAuthAsync("api/auth/login", request, "Authentication failed. Please verify your credentials.");

    public Task<AuthResponse> RegisterAsync(RegisterRequest request) =>
        SendAuthAsync("api/auth/register", request, "Registration failed.");

    /// <summary>
    /// Login and registration: on success the envelope holds the AuthResponse (with the token),
    /// on error the envelope's errorMessage is shown on the form.
    /// </summary>
    private async Task<AuthResponse> SendAuthAsync(string url, object request, string defaultError)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(url, request);
            var envelope = await response.Content.ReadEnvelopeAsync<AuthResponse>();

            if (response.IsSuccessStatusCode && envelope?.Result is { Success: true } result && !string.IsNullOrEmpty(result.Token))
            {
                await _authStateProvider.MarkUserAsAuthenticated(result.Token);
                return result;
            }

            return new AuthResponse
            {
                Success = false,
                Message = string.IsNullOrWhiteSpace(envelope?.ErrorMessage) ? defaultError : envelope.ErrorMessage
            };
        }
        catch (Exception ex)
        {
            return new AuthResponse
            {
                Success = false,
                Message = $"Unable to connect to server: {ex.Message}"
            };
        }
    }

    public async Task<UserDto?> GetCurrentUserAsync()
    {
        try
        {
            return await _httpClient.GetEnvelopeResultAsync<UserDto>("api/auth/me");
        }
        catch
        {
            return null;
        }
    }

    public async Task<CaptchaConfigDto?> GetCaptchaConfigAsync()
    {
        try
        {
            return await _httpClient.GetEnvelopeResultAsync<CaptchaConfigDto>("api/auth/captcha");
        }
        catch
        {
            return null;
        }
    }

    public async Task LogoutAsync()
    {
        await _authStateProvider.MarkUserAsLoggedOut();
        // the cart is saved in the browser: on a shared computer the next person must not find it
        _cart?.Clear();
    }
}
