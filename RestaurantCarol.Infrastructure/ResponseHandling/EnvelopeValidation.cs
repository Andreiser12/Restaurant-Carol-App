using Microsoft.AspNetCore.Mvc;

namespace RestaurantCarol.Infrastructure.ResponseHandling;

/// <summary>
/// [ApiController] checks the validation attributes of the request ([Required], [NoHtml]...) before the
/// action runs. By default it answers with a ProblemDetails object; here it answers with an Envelope too,
/// with all the validation messages joined in errorMessage.
/// </summary>
public static class EnvelopeValidation
{
    public static IActionResult CreateInvalidModelStateResponse(ActionContext context)
    {
        var messages = context.ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "The request is not valid." : error.ErrorMessage)
            .Distinct()
            .ToList();

        var message = messages.Count > 0 ? string.Join(" ", messages) : "The request is not valid.";
        return new BadRequestObjectResult(Envelope.Error(message));
    }
}
