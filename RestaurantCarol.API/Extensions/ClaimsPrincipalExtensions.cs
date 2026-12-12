using System.Security.Claims;

namespace RestaurantCarol.API.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Id-ul utilizatorului logat, citit din tokenul JWT (claim-ul NameIdentifier).
    /// Tokenul este semnat de server, deci valoarea nu poate fi falsificata de client,
    /// spre deosebire de un id trimis in URL sau in body.
    /// </summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(value, out var id))
            throw new UnauthorizedAccessException("Tokenul nu contine id-ul utilizatorului.");
        return id;
    }
}
