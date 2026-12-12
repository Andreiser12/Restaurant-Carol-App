using RestaurantCarol.Domain.Interfaces;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Parolele se salveaza doar ca hash BCrypt. BCrypt adauga automat un "salt"
/// (valoare aleatoare) si este intentionat lent (factor de cost 11 = 2^11 iteratii),
/// ca o parola furata din baza de date sa nu poata fi ghicita rapid prin forta bruta.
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
            // Valoarea din baza de date nu este un hash BCrypt valid
            // (de exemplu o parola veche salvata in clar) => autentificarea esueaza.
            return false;
        }
    }
}
