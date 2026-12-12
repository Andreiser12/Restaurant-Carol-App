namespace RestaurantCarol.Web;

/// <summary>
/// Antetele HTTP de securitate ale site-ului (verificate de extensia Security Headers Inspector):
///  - Content-Security-Policy: de unde are voie pagina sa incarce scripturi, stiluri, imagini si date.
///    Scripturi: doar ale site-ului + Google reCAPTCHA; 'wasm-unsafe-eval' e necesar pentru Blazor WebAssembly.
///    Date si imagini: site-ul si API-ul local. frame-ancestors 'none': pagina nu poate fi pusa intr-un iframe.
///  - Strict-Transport-Security (HSTS): browserul va folosi doar HTTPS pentru acest site, un an.
///  - X-Frame-Options: DENY (acelasi lucru ca frame-ancestors, pentru browserele vechi) - impotriva clickjacking.
///  - X-Content-Type-Options: nosniff - browserul nu ghiceste tipul fisierelor.
///  - Referrer-Policy - catre alte site-uri se trimite doar domeniul, nu adresa completa a paginii.
///  - Permissions-Policy - site-ul nu foloseste camera, microfonul sau locatia.
///  - Cross-Origin-Opener-Policy - alte ferestre deschise nu pot controla pagina.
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

        // HSTS are sens doar pe HTTPS (browserele il ignora pe HTTP).
        if (context.Request.IsHttps)
            headers["Strict-Transport-Security"] = "max-age=31536000";

        return _next(context);
    }
}
