using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using RestaurantCarol.Domain.Interfaces;

namespace RestaurantCarol.Gateway.Captcha;

/// <summary>
/// Google reCAPTCHA v2 (casuta "Nu sunt robot").
///
/// Configurare (appsettings.json, sectiunea "Recaptcha"):
///   SiteKey / SecretKey - implicit sunt cheile oficiale de TEST de la Google, care accepta orice
///   raspuns si afiseaza mesajul "doar pentru testare". Pentru chei reale: google.com/recaptcha/admin
///   (tip "Challenge (v2)", domeniu "localhost"), iar cheia secreta se pune in user-secrets:
///     dotnet user-secrets set "Recaptcha:SecretKey" "..." --project RestaurantCarol.API
///   Enabled - false dezactiveaza verificarea (ex: pentru teste automate).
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
        IsEnabled = !bool.TryParse(section["Enabled"], out var enabled) || enabled; // implicit: activat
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
            return false; // Google indisponibil: mai bine refuzam decat sa lasam botii sa treaca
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
