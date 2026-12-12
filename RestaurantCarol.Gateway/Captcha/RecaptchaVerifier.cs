using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using RestaurantCarol.Domain.Interfaces;

namespace RestaurantCarol.Gateway.Captcha;

/// <summary>
/// Google reCAPTCHA v2 (the "I'm not a robot" box).
///
/// Configuration (appsettings.json, "Recaptcha" section):
///   SiteKey / SecretKey - by default Google's official TEST keys, which accept any
///   answer and show the message "for testing purposes only". For real keys: google.com/recaptcha/admin
///   (type "Challenge (v2)", domain "localhost"); the keys go in user secrets:
///     dotnet user-secrets set "Recaptcha:SecretKey" "..." --project RestaurantCarol.API
///   Enabled - false disables the check (e.g. for automated tests).
/// </summary>
public class RecaptchaVerifier : ICaptchaVerifier
{
    private const string VerifyUrl = "https://www.google.com/recaptcha/api/siteverify";

    private readonly HttpClient _http;
    private readonly string _secretKey;

    public RecaptchaVerifier(HttpClient http, IConfiguration configuration)
    {
        _http = http;
        var section = configuration.GetSection("Recaptcha");
        IsEnabled = !bool.TryParse(section["Enabled"], out var enabled) || enabled; // enabled by default
        SiteKey = section["SiteKey"] ?? string.Empty;
        _secretKey = section["SecretKey"] ?? string.Empty;
    }

    public bool IsEnabled { get; }

    public string SiteKey { get; }

    public async Task<bool> VerifyAsync(string? token, string? remoteIp)
    {
        if (!IsEnabled)
            return true;
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(_secretKey))
            return false;

        var form = new Dictionary<string, string> { ["secret"] = _secretKey, ["response"] = token };
        if (!string.IsNullOrEmpty(remoteIp))
            form["remoteip"] = remoteIp;

        try
        {
            using var response = await _http.PostAsync(VerifyUrl, new FormUrlEncodedContent(form));
            if (!response.IsSuccessStatusCode)
                return false;

            var result = await response.Content.ReadFromJsonAsync<SiteVerifyResponse>();
            return result?.Success == true;
        }
        catch (HttpRequestException)
        {
            return false; // Google unavailable: better to refuse than to let bots through
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    private sealed class SiteVerifyResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("error-codes")]
        public string[]? ErrorCodes { get; set; }
    }
}
