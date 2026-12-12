using Microsoft.AspNetCore.Http;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// HTTP security headers added to every API response:
///  - X-Content-Type-Options: nosniff  -> the browser does not "guess" the file type; a file
///    served as an image cannot be interpreted as HTML/JavaScript (XSS protection).
///  - Content-Security-Policy          -> API responses cannot load or run anything
///    (default-src 'none'); exception: the Swagger page, which needs its scripts.
///  - X-Frame-Options / frame-ancestors -> nobody can put the API in an iframe (clickjacking).
///  - Referrer-Policy, Permissions-Policy -> no addresses are sent to other sites and
///    camera, microphone or location are never requested.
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

        // HSTS: the browser will use only HTTPS for the API (it only makes sense on an HTTPS connection).
        if (context.Request.IsHttps)
            headers["Strict-Transport-Security"] = "max-age=31536000";

        return _next(context);
    }
}
