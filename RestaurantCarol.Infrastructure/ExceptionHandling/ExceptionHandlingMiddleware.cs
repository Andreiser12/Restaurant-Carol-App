using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.Infrastructure.ExceptionHandling;

/// <summary>
/// Middleware = a "link" in the chain every HTTP request goes through.
/// This one wraps the rest of the chain in a try/catch and turns the application's
/// exceptions into HTTP responses with the right code and a { "message": "..." } body.
/// This way the controllers do not need a try/catch for every action.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (NotFoundException ex)
        {
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, ex.Message);
        }
        catch (BadRequestException ex)
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (Microsoft.AspNetCore.Http.BadHttpRequestException ex)
        {
            // Request rejected by the server before the controller, e.g. the body exceeds RequestSizeLimit (413).
            var message = ex.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "The file is too large. The maximum allowed size is 12 MB."
                : "The request is not valid.";
            await WriteErrorAsync(context, ex.StatusCode, message);
        }
        catch (Exception ex)
        {
            // The technical details stay in the log; the client gets a generic message,
            // so it does not learn the internal structure of the application (table names etc.).
            _logger.LogError(ex, "Unexpected error on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError,
                "An unexpected error occurred. Please try again.");
        }
    }

    /// <summary>The error is sent in an Envelope: { "result": null, "errorMessage": "...", "timeGenerated": "..." }.</summary>
    private static Task WriteErrorAsync(HttpContext context, int statusCode, string message) =>
        context.Response.WriteEnvelopeErrorAsync(statusCode, message);
}
