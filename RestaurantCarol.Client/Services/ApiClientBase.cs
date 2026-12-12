using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Client.Auth;

namespace RestaurantCarol.Client.Services;

/// <summary>
/// The (abstract) base class for the HTTP clients that need authentication.
/// It holds the common logic only once: sending the request, reading the JSON
/// and turning the errors (401, 403, 400, 404, 500, server down) into messages.
/// The derived classes (OrderHttpClient, AddressHttpClient, DishAdminHttpClient)
/// only write the URL and the response type.
/// </summary>
public abstract class ApiClientBase
{
    protected readonly HttpClient Http;
    private readonly CustomAuthStateProvider _authStateProvider;

    protected ApiClientBase(HttpClient http, AuthenticationStateProvider authStateProvider)
    {
        Http = http;
        _authStateProvider = (CustomAuthStateProvider)authStateProvider;
    }

    protected Task<ApiResult<T>> GetAsync<T>(string url) =>
        SendAsync<T>(() => Http.GetAsync(url));

    protected Task<ApiResult<T>> PostAsync<T>(string url, object? body = null) =>
        SendAsync<T>(() => body is null ? Http.PostAsync(url, null) : Http.PostAsJsonAsync(url, body));

    /// <summary>Sends ready-built content (e.g. a multipart form with a file).</summary>
    protected Task<ApiResult<T>> PostContentAsync<T>(string url, HttpContent content) =>
        SendAsync<T>(() => Http.PostAsync(url, content));

    protected Task<ApiResult<T>> PutAsync<T>(string url, object? body = null) =>
        SendAsync<T>(() => body is null ? Http.PutAsync(url, null) : Http.PutAsJsonAsync(url, body));

    protected Task<ApiResult<T>> DeleteAsync<T>(string url) =>
        SendAsync<T>(() => Http.DeleteAsync(url));

    private async Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send)
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (HttpRequestException)
        {
            // the request did not even reach the server (API down, no internet, CORS)
            return ApiResult<T>.Fail("The server is not responding. Check the connection and try again.");
        }
        catch (TaskCanceledException)
        {
            return ApiResult<T>.Fail("The server took too long to answer. Try again.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                // 204 No Content: there is no body to read (e.g. a successful delete)
                if (response.StatusCode == HttpStatusCode.NoContent)
                    return ApiResult<T>.Ok(default);

                try
                {
                    return ApiResult<T>.Ok(await response.Content.ReadFromJsonAsync<T>());
                }
                catch (JsonException)
                {
                    return ApiResult<T>.Fail("The server sent an unexpected response.");
                }
            }

            switch (response.StatusCode)
            {
                case HttpStatusCode.Unauthorized:
                    // expired or invalid token: we delete it, and the protected pages will ask for login
                    await _authStateProvider.MarkUserAsLoggedOut();
                    return ApiResult<T>.Fail("The session has expired. Please log in again.");
                case HttpStatusCode.Forbidden:
                    return ApiResult<T>.Fail("Your account is not allowed to perform this action.");
                default:
                    return ApiResult<T>.Fail(await ReadErrorMessageAsync(response));
            }
        }
    }

    /// <summary>
    /// The API sends errors in two forms:
    ///  1) { "message": "..." }                       - from ExceptionHandlingMiddleware
    ///  2) { "errors": { "Field": ["message", ...] } } - automatic [ApiController] validation
    /// </summary>
    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response)
    {
        var fallback = $"The operation did not succeed (code {(int)response.StatusCode}). Try again.";
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return fallback;

            if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                return message.GetString() ?? fallback;

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var messages = errors.EnumerateObject()
                    .SelectMany(field => field.Value.ValueKind == JsonValueKind.Array
                        ? field.Value.EnumerateArray().Select(e => e.GetString())
                        : Enumerable.Empty<string?>())
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .Distinct()
                    .ToList();
                if (messages.Count > 0) return string.Join(" ", messages);
            }
        }
        catch (JsonException)
        {
            // the body was not JSON (e.g. a proxy's HTML error page)
        }
        return fallback;
    }
}
