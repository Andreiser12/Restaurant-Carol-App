using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RestaurantCarol.Infrastructure.Logging;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Protectie CSRF (Cross-Site Request Forgery).
///
/// Atacul: un site strain face browserul victimei sa trimita o cerere catre API-ul nostru
/// (ex: un formular ascuns care plaseaza sau anuleaza o comanda).
///
/// Apararea are doua straturi:
///  1. Autentificarea se face cu token JWT in antetul Authorization, NU cu cookie.
///     Browserul ataseaza automat cookie-urile, dar niciodata antetul Authorization,
///     deci o cerere pornita de un site strain ajunge la API fara token (401).
///  2. Acest middleware: orice cerere care modifica date (POST, PUT, PATCH, DELETE) trebuie
///     sa vina de pe unul dintre site-urile noastre. Browserele trimit obligatoriu antetul
///     Origin la astfel de cereri, iar un site nu il poate falsifica. Daca Origin lipseste,
///     se verifica Referer. Cererile fara niciunul (aplicatii care nu sunt browsere, ex: Postman)
///     nu pot fi pornite de un site strain, deci sunt lasate sa treaca.
/// </summary>
public class CsrfProtectionMiddleware
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get, HttpMethods.Head, HttpMethods.Options, HttpMethods.Trace
    };

    private readonly RequestDelegate _next;
    private readonly HashSet<string> _allowedOrigins;
    private readonly ILogger _activityLog;

    public CsrfProtectionMiddleware(RequestDelegate next, AllowedOrigins allowedOrigins, ILoggerFactory loggerFactory)
    {
        _next = next;
        _allowedOrigins = allowedOrigins.Origins;
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (SafeMethods.Contains(context.Request.Method) || IsTrustedSource(context.Request))
        {
            await _next(context);
            return;
        }

        _activityLog.LogWarning("CSRF: cerere {Method} {Path} blocata, venita de pe {Source}",
            context.Request.Method, context.Request.Path.Value, DescribeSource(context.Request));

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { message = "Cererea a fost blocata: nu provine de pe site-ul Restaurant Carol." });
    }

    private bool IsTrustedSource(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin))
            return IsAllowed(origin, request);

        var referer = request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer))
            return Uri.TryCreate(referer, UriKind.Absolute, out var uri) && IsAllowed(uri.GetLeftPart(UriPartial.Authority), request);

        return true; // nu e un browser (fara Origin si Referer): nu poate fi un atac CSRF
    }

    private bool IsAllowed(string origin, HttpRequest request)
    {
        if (_allowedOrigins.Contains(origin.TrimEnd('/')))
            return true;

        // Pagina servita chiar de API (ex: Swagger) are aceeasi origine ca API-ul.
        var self = $"{request.Scheme}://{request.Host}";
        return string.Equals(origin.TrimEnd('/'), self, StringComparison.OrdinalIgnoreCase);
    }

    private static string DescribeSource(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        return !string.IsNullOrEmpty(origin) ? origin : request.Headers.Referer.ToString();
    }
}

/// <summary>Site-urile care au voie sa apeleze API-ul (configurare: "Cors:AllowedOrigins").</summary>
public class AllowedOrigins
{
    public AllowedOrigins(IEnumerable<string> origins)
    {
        Origins = new HashSet<string>(origins.Select(o => o.TrimEnd('/')), StringComparer.OrdinalIgnoreCase);
    }

    public HashSet<string> Origins { get; }
}
