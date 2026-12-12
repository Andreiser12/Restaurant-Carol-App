using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace RestaurantCarol.Infrastructure.Logging;

/// <summary>
/// Inregistreaza in jurnalul de activitate fiecare cerere facuta catre API:
/// cine (email + rol sau "oaspete"), ce (metoda + adresa), rezultatul (codul HTTP) si durata.
/// Se pune DUPA UseAuthentication, ca utilizatorul din token sa fie deja cunoscut.
/// </summary>
public class UserActivityMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger _logger;

    public UserActivityMiddleware(RequestDelegate next, ILoggerFactory loggerFactory)
    {
        _next = next;
        _logger = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Doar cererile catre API (nu si Swagger sau fisiere statice).
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await _next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await _next(context);
            Write(context, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            // Exceptia e transformata in raspuns de ExceptionHandlingMiddleware (mai sus in lant),
            // deci aici codul final nu e inca setat: il deducem din tipul exceptiei.
            var status = ex switch
            {
                ExceptionHandling.NotFoundException => StatusCodes.Status404NotFound,
                ExceptionHandling.BadRequestException => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status500InternalServerError
            };
            Write(context, status, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    private void Write(HttpContext context, int statusCode, long elapsedMs)
    {
        var level = statusCode >= 500 ? LogLevel.Error
                  : statusCode >= 400 ? LogLevel.Warning
                  : LogLevel.Information;

        _logger.Log(level,
            "{User} | {Method} {Path}{Query} | {StatusCode} | {ElapsedMs} ms | IP {Ip}",
            DescribeUser(context.User),
            context.Request.Method,
            context.Request.Path.Value,
            context.Request.QueryString.Value,
            statusCode,
            elapsedMs,
            context.Connection.RemoteIpAddress?.ToString() ?? "-");
    }

    public static string DescribeUser(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return "oaspete";

        var email = user.FindFirstValue(ClaimTypes.Email) ?? "?";
        var role = user.FindFirstValue(ClaimTypes.Role) ?? "?";
        return $"{email} ({role})";
    }
}
