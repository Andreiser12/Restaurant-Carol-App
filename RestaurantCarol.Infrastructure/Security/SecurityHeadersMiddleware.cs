using Microsoft.AspNetCore.Http;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Antete HTTP de securitate adaugate la fiecare raspuns al API-ului:
///  - X-Content-Type-Options: nosniff  -> browserul nu "ghiceste" tipul fisierului; un fisier
///    servit ca imagine nu poate fi interpretat ca HTML/JavaScript (protectie XSS).
///  - Content-Security-Policy          -> raspunsurile API-ului nu pot incarca sau rula nimic
///    (default-src 'none'); exceptie: pagina Swagger, care are nevoie de scripturile ei.
///  - X-Frame-Options / frame-ancestors -> nimeni nu poate include API-ul intr-un iframe (clickjacking).
///  - Referrer-Policy, Permissions-Policy -> nu se trimit adrese catre alte site-uri si
///    nu se cer camera, microfon sau locatie.
/// </summary>
public class SecurityHeadersMiddleware
{
    private const string ApiPolicy = "default-src 'none'; img-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

        if (!context.Request.Path.StartsWithSegments("/swagger"))
            headers["Content-Security-Policy"] = ApiPolicy;

        // HSTS: browserul va folosi doar HTTPS pentru API (are sens doar pe o conexiune HTTPS).
        if (context.Request.IsHttps)
            headers["Strict-Transport-Security"] = "max-age=31536000";

        return _next(context);
    }
}
