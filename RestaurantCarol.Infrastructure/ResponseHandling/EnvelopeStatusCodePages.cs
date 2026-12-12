using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace RestaurantCarol.Infrastructure.ResponseHandling;

/// <summary>
/// Some error answers are produced by ASP.NET Core itself, without a body: an address that does not exist (404),
/// a method that is not supported (405), a body that is not JSON (415)... For the /api addresses they also
/// get an Envelope, so the client always finds the message in errorMessage.
/// </summary>
public static class EnvelopeStatusCodePages
{
    public static IApplicationBuilder UseEnvelopeStatusCodePages(this IApplicationBuilder app) =>
        app.UseStatusCodePages(async statusContext =>
        {
            var context = statusContext.HttpContext;
            var response = context.Response;

            // only the API (the /uploads files and the .htaccess blocks keep their plain answers)
            // and only empty answers (the others already have their envelope)
            if (!context.Request.Path.StartsWithSegments("/api") || response.HasStarted || response.ContentType is not null)
                return;

            await response.WriteAsJsonAsync(Envelope.Error(MessageFor(response.StatusCode)));
        });

    private static string MessageFor(int statusCode) => statusCode switch
    {
        StatusCodes.Status404NotFound => "The requested address does not exist on the server.",
        StatusCodes.Status405MethodNotAllowed => "This operation is not supported at this address.",
        StatusCodes.Status415UnsupportedMediaType => "The request format is not supported (send JSON).",
        _ => $"The request could not be processed (code {statusCode})."
    };
}
