using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.Validation;

/// <summary>
/// Protectie XSS la intrare: respinge textele care contin caracterele &lt; sau &gt;
/// (adica orice etichete HTML, ex: &lt;script&gt;). Numele, adresele si descrierile nu au
/// nevoie de ele, deci un astfel de text este fie o greseala, fie o incercare de atac.
///
/// Este a doua linie de aparare: Blazor oricum codifica (encode) textul la afisare,
/// deci chiar si un text vechi din baza de date ar aparea ca text, nu ca HTML executat.
/// Ruleaza atat in browser (EditForm), cat si pe server (validarea automata [ApiController]).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NoHtmlAttribute : ValidationAttribute
{
    public NoHtmlAttribute()
        : base("Campul {0} nu poate contine caracterele < sau >.")
    {
    }

    public override bool IsValid(object? value) =>
        value is not string text || text.IndexOfAny(new[] { '<', '>' }) < 0;
}
