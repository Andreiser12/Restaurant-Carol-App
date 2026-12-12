namespace RestaurantCarol.Web;

/// <summary>
/// The site's HTTP security headers (checked by the Security Headers Inspector extension):
///  - Content-Security-Policy: where the page may load scripts, styles, images and data from.
///    Scripts: only the site's own + Google reCAPTCHA; 'wasm-unsafe-eval' is required by Blazor WebAssembly.
///    Data and images: the site and the local API. frame-ancestors 'none': the page cannot be put in an iframe.
///  - Strict-Transport-Security (HSTS): the browser will use only HTTPS for this site, for a year.
///  - X-Frame-Options: DENY (the same as frame-ancestors, for old browsers) - against clickjacking.
///  - X-Content-Type-Options: nosniff - the browser does not guess the file type.
///  - Referrer-Policy - only the domain is sent to other sites, not the full page address.
///  - Permissions-Policy - the site does not use the camera, microphone or location.
///  - Cross-Origin-Opener-Policy - other open windows cannot control the page.
/// </summary>
public class SiteSecurityHeadersMiddleware
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'wasm-unsafe-eval' https://www.google.com/recaptcha/ https://www.gstatic.com/recaptcha/; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: https://localhost:7243 http://localhost:5248; " +
        "connect-src 'self' https://localhost:7243 http://localhost:5248; " +
        "frame-src https://www.google.com/recaptcha/ https://recaptcha.google.com/recaptcha/; " +
        "font-src 'self'; media-src 'self'; object-src 'none'; " +
        "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    private readonly RequestDelegate _next;

    public SiteSecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["Content-Security-Policy"] = ContentSecurityPolicy;
        headers["X-Frame-Options"] = "DENY";
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";

        // HSTS only makes sense on HTTPS (browsers ignore it on HTTP).
        if (context.Request.IsHttps)
            headers["Strict-Transport-Security"] = "max-age=31536000";

        return _next(context);
    }
}
