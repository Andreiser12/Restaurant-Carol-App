using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace RestaurantCarol.Infrastructure.ExceptionHandling;

/// <summary>
/// Middleware = o "veriga" din lantul prin care trece fiecare cerere HTTP.
/// Acesta invaluie restul lantului intr-un try/catch si transforma exceptiile
/// aplicatiei in raspunsuri HTTP cu codul potrivit si un mesaj { "message": "..." }.
/// Astfel controllerele nu mai au nevoie de try/catch pentru fiecare actiune.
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
            // Cerere respinsa de server inainte de controller, ex: corpul depaseste RequestSizeLimit (413).
            var message = ex.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "Fisierul trimis este prea mare. Dimensiunea maxima permisa este 12 MB."
                : "Cererea nu este valida.";
            await WriteErrorAsync(context, ex.StatusCode, message);
        }
        catch (Exception ex)
        {
            // Detaliile tehnice raman in log; clientul primeste un mesaj generic,
            // ca sa nu afle structura interna a aplicatiei (nume de tabele etc.).
            _logger.LogError(ex, "Eroare neasteptata la {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError,
                "A aparut o eroare neasteptata. Incearca din nou.");
        }
    }

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { message });
    }
}
