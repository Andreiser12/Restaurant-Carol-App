using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Client.Auth;

namespace RestaurantCarol.Client.Services;

/// <summary>
/// Clasa de baza (abstracta) pentru clientii HTTP care cer autentificare.
/// Contine o singura data logica comuna: trimiterea cererii, citirea JSON-ului
/// si transformarea erorilor (401, 403, 400, 404, 500, server oprit) in mesaje.
/// Clasele derivate (OrderHttpClient, AddressHttpClient, DishAdminHttpClient)
/// scriu doar URL-ul si tipul raspunsului.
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

    /// <summary>Trimite un continut gata construit (ex: formular multipart cu un fisier).</summary>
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
            // cererea nici nu a ajuns la server (API oprit, fara internet, CORS)
            return ApiResult<T>.Fail("Serverul nu raspunde. Verifica conexiunea si incearca din nou.");
        }
        catch (TaskCanceledException)
        {
            return ApiResult<T>.Fail("Serverul a raspuns prea greu. Incearca din nou.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                // 204 No Content: nu exista corp de citit (ex: stergere reusita)
                if (response.StatusCode == HttpStatusCode.NoContent)
                    return ApiResult<T>.Ok(default);

                try
                {
                    return ApiResult<T>.Ok(await response.Content.ReadFromJsonAsync<T>());
                }
                catch (JsonException)
                {
                    return ApiResult<T>.Fail("Serverul a trimis un raspuns neasteptat.");
                }
            }

            switch (response.StatusCode)
            {
                case HttpStatusCode.Unauthorized:
                    // token expirat sau invalid: il stergem, iar paginile protejate vor cere logarea
                    await _authStateProvider.MarkUserAsLoggedOut();
                    return ApiResult<T>.Fail("Sesiunea a expirat. Autentifica-te din nou.");
                case HttpStatusCode.Forbidden:
                    return ApiResult<T>.Fail("Contul tau nu are dreptul sa faca aceasta actiune.");
                default:
                    return ApiResult<T>.Fail(await ReadErrorMessageAsync(response));
            }
        }
    }

    /// <summary>
    /// API-ul trimite erorile in doua forme:
    ///  1) { "message": "..." }                       - din ExceptionHandlingMiddleware
    ///  2) { "errors": { "Camp": ["mesaj", ...] } }   - validarea automata [ApiController]
    /// </summary>
    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response)
    {
        var fallback = $"Operatia nu a reusit (cod {(int)response.StatusCode}). Incearca din nou.";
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
            // corpul nu era JSON (ex: pagina HTML de eroare a unui proxy)
        }
        return fallback;
    }
}
