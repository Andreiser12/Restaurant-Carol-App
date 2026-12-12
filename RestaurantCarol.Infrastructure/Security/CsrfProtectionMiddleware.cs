using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RestaurantCarol.Application.Logging;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// CSRF (Cross-Site Request Forgery) protection.
///
/// The attack: a foreign site makes the victim's browser send a request to our API
/// (e.g. a hidden form that places or cancels an order).
///
/// The defence has two layers:
///  1. Authentication uses a JWT token in the Authorization header, NOT a cookie.
///     The browser attaches cookies automatically, but never the Authorization header,
///     so a request started by a foreign site reaches the API without a token (401).
///  2. This middleware: every request that changes data (POST, PUT, PATCH, DELETE) must
///     come from one of our sites. Browsers always send the Origin header
///     with such requests, and a site cannot fake it. If Origin is missing,
///     Referer is checked. Requests with neither (non-browser applications, e.g. Postman)
///     cannot be started by a foreign site, so they are let through.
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

        _activityLog.LogWarning("CSRF: {Method} {Path} request blocked, coming from {Source}",
            context.Request.Method, context.Request.Path.Value, DescribeSource(context.Request));

        await context.Response.WriteEnvelopeErrorAsync(StatusCodes.Status403Forbidden,
            "The request was blocked: it does not come from the Restaurant Carol site.");
    }

    private bool IsTrustedSource(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin))
            return IsAllowed(origin, request);

        var referer = request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer))
            return Uri.TryCreate(referer, UriKind.Absolute, out var uri) && IsAllowed(uri.GetLeftPart(UriPartial.Authority), request);

        return true; // not a browser (no Origin or Referer): it cannot be a CSRF attack
    }

    private bool IsAllowed(string origin, HttpRequest request)
    {
        if (_allowedOrigins.Contains(origin.TrimEnd('/')))
            return true;

        // A page served by the API itself (e.g. Swagger) has the same origin as the API.
        var self = $"{request.Scheme}://{request.Host}";
        return string.Equals(origin.TrimEnd('/'), self, StringComparison.OrdinalIgnoreCase);
    }

    private static string DescribeSource(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        return !string.IsNullOrEmpty(origin) ? origin : request.Headers.Referer.ToString();
    }
}

/// <summary>The sites allowed to call the API (configuration: "Cors:AllowedOrigins").</summary>
public class AllowedOrigins
{
    public AllowedOrigins(IEnumerable<string> origins)
    {
        Origins = new HashSet<string>(origins.Select(o => o.TrimEnd('/')), StringComparer.OrdinalIgnoreCase);
    }

    public HashSet<string> Origins { get; }
}
