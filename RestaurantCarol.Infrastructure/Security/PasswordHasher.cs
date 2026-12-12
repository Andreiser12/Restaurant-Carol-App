using RestaurantCarol.Domain.Interfaces;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Passwords are saved only as BCrypt hashes. BCrypt adds a "salt" automatically
/// (a random value) and is intentionally slow (cost factor 11 = 2^11 iterations),
/// so a password stolen from the database cannot be guessed quickly by brute force.
/// </summary>
public class PasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 11;

    public string Hash(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // The value in the database is not a valid BCrypt hash
            // (for example an old password saved in plain text) => authentication fails.
            return false;
        }
    }
}
