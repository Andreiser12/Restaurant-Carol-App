using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace RestaurantCarol.Infrastructure.ResponseHandling;

public static class EnvelopeExtensions
{
    public static Envelope<T> ToEnvelope<T>(this T result)
    {
        return Envelope.Ok(result);
    }

    /// <summary>200 OK with the data in the envelope.</summary>
    public static OkObjectResult OkEnvelope<T>(this ControllerBase controller, T result)
    {
        return controller.Ok(Envelope.Ok(result));
    }

    /// <summary>200 OK with an empty envelope (the operation succeeded, there is no data to send back).</summary>
    public static OkObjectResult OkEnvelope(this ControllerBase controller)
    {
        return controller.Ok(Envelope.Ok());
    }

    /// <summary>An error status code (400 by default) with the message in the envelope.</summary>
    public static ObjectResult ErrorEnvelope(this ControllerBase controller, string errorMessage, int statusCode = 400)
    {
        return controller.StatusCode(statusCode, Envelope.Error(errorMessage));
    }

    public static ObjectResult ErrorEnvelope<T>(this ControllerBase controller, string errorMessage, int statusCode = 400)
    {
        return controller.StatusCode(statusCode, Envelope.Error<T>(errorMessage));
    }

    /// <summary>
    /// For the middlewares (errors, CSRF, rate limiting), which answer before reaching a controller:
    /// the same envelope, written directly to the response.
    /// </summary>
    public static Task WriteEnvelopeErrorAsync(this HttpResponse response, int statusCode, string errorMessage)
    {
        response.StatusCode = statusCode;
        return response.WriteAsJsonAsync(Envelope.Error(errorMessage));
    }
}
