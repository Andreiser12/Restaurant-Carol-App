namespace RestaurantCarol.Shared.DTOs.Auth;

/// <summary>What the page needs to show the CAPTCHA widget.</summary>
public class CaptchaConfigDto
{
    public bool Enabled { get; set; }

    /// <summary>The public reCAPTCHA key (not secret: it appears in the page anyway).</summary>
    public string SiteKey { get; set; } = string.Empty;
}
