namespace RestaurantCarol.Domain.Interfaces;

/// <summary>
/// CAPTCHA check ("I'm not a robot"). The browser receives a token after the user
/// solves the challenge; the server sends it to the provider (Google reCAPTCHA) to find out whether it is valid.
/// The implementation is in the Gateway layer.
/// </summary>
public interface ICaptchaVerifier
{
    /// <summary>false if the CAPTCHA check is disabled in the configuration.</summary>
    bool IsEnabled { get; }

    /// <summary>The public key, used by the page to show the widget.</summary>
    string SiteKey { get; }

    /// <summary>true if the token is valid (each token can be used only once).</summary>
    Task<bool> VerifyAsync(string? token, string? remoteIp);
}
