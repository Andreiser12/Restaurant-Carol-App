namespace RestaurantCarol.Domain.Interfaces;

/// <summary>
/// Verificarea CAPTCHA ("Nu sunt robot"). Browserul primeste un token dupa ce utilizatorul
/// rezolva provocarea; serverul il trimite furnizorului (Google reCAPTCHA) ca sa afle daca e valid.
/// Implementarea se afla in stratul Gateway.
/// </summary>
public interface ICaptchaVerifier
{
    /// <summary>false daca verificarea CAPTCHA este dezactivata din configurare.</summary>
    bool IsEnabled { get; }

    /// <summary>Cheia publica, folosita de pagina pentru a afisa widget-ul.</summary>
    string SiteKey { get; }

    /// <summary>true daca tokenul este valid (fiecare token poate fi folosit o singura data).</summary>
    Task<bool> VerifyAsync(string? token, string? remoteIp);
}
