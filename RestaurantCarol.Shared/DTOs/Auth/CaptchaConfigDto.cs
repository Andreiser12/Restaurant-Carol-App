namespace RestaurantCarol.Shared.DTOs.Auth;

/// <summary>Ce are nevoie pagina ca sa afiseze widget-ul CAPTCHA.</summary>
public class CaptchaConfigDto
{
    public bool Enabled { get; set; }

    /// <summary>Cheia publica reCAPTCHA (nu e secreta: apare oricum in pagina).</summary>
    public string SiteKey { get; set; } = string.Empty;
}
