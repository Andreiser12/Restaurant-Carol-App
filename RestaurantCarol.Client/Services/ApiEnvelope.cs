using System.Net.Http.Json;
using System.Text.Json;

namespace RestaurantCarol.Client.Services;

/// <summary>
/// Every response of the API comes in an envelope (Envelope&lt;T&gt; in RestaurantCarol.Infrastructure):
///   { "result": ...data..., "errorMessage": null | "...", "timeGenerated": "..." }
/// This class only reads it in the browser (the server's Envelope cannot be deserialized:
/// it has no public constructor and lives in a server-side project).
/// </summary>
public sealed class ApiEnvelope<T>
{
    public T? Result { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime TimeGenerated { get; set; }
}

public static class ApiEnvelopeExtensions
{
    /// <summary>Reads the envelope from a response body; null when the body is empty or not an envelope.</summary>
    public static async Task<ApiEnvelope<T>?> ReadEnvelopeAsync<T>(this HttpContent content)
    {
        try
        {
            return await content.ReadFromJsonAsync<ApiEnvelope<T>>();
        }
        catch (JsonException)
        {
            return null; // empty body or not JSON (e.g. a proxy's HTML error page)
        }
    }

    /// <summary>GET + reads the data from the envelope. Like GetFromJsonAsync, it throws if the request fails.</summary>
    public static async Task<T?> GetEnvelopeResultAsync<T>(this HttpClient http, string url)
    {
        var envelope = await http.GetFromJsonAsync<ApiEnvelope<T>>(url);
        return envelope is null ? default : envelope.Result;
    }
}
