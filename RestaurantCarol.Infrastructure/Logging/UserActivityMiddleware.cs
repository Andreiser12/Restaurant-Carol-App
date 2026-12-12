using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Application.Logging;

namespace RestaurantCarol.Infrastructure.Logging;

/// <summary>
/// Writes every request made to the API to the activity log:
/// who (email + role, or "guest"), what (method + address), the result (HTTP code) and the duration.
/// It is placed AFTER UseAuthentication, so the user from the token is already known.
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
        // Only the API requests (not Swagger or static files).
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
            // The exception is turned into a response by ExceptionHandlingMiddleware (earlier in the chain),
            // so the final code is not set yet here: it is deduced from the exception type.
            var status = ex switch
            {
                NotFoundException => StatusCodes.Status404NotFound,
                BadRequestException => StatusCodes.Status400BadRequest,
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
            return "guest";

        var email = user.FindFirstValue(ClaimTypes.Email) ?? "?";
        var role = user.FindFirstValue(ClaimTypes.Role) ?? "?";
        return $"{email} ({role})";
    }
}
