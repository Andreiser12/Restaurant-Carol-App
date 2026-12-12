using System.Security.Claims;

namespace RestaurantCarol.API.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The id of the logged-in user, read from the JWT token (the NameIdentifier claim).
    /// The token is signed by the server, so the value cannot be faked by the client,
    /// unlike an id sent in the URL or in the body.
    /// </summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(value, out var id))
            throw new UnauthorizedAccessException("The token does not contain the user id.");
        return id;
    }
}
