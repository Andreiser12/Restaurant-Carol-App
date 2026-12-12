using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.Validation;

/// <summary>
/// Input XSS protection: rejects texts that contain the characters &lt; or &gt;
/// (that is, any HTML tags, e.g. &lt;script&gt;). Names, addresses and descriptions do not
/// need them, so such a text is either a mistake or an attack attempt.
///
/// It is the second line of defence: Blazor encodes the text when displaying it anyway,
/// so even an old text from the database would appear as text, not as executed HTML.
/// It runs both in the browser (EditForm) and on the server (automatic [ApiController] validation).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NoHtmlAttribute : ValidationAttribute
{
    public NoHtmlAttribute()
        : base("The {0} field cannot contain the characters < or >.")
    {
    }

    public override bool IsValid(object? value) =>
        value is not string text || text.IndexOfAny(new[] { '<', '>' }) < 0;
}
