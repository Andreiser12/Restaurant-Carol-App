using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Persistence;

namespace RestaurantCarol.Gateway.Repositories;

/// <summary>
/// Toate operatiile primesc si id-ul utilizatorului: procedurile stocate verifica
/// ca adresa ii apartine (altfel arunca eroarea 51004), ca un client sa nu poata
/// modifica adresele altui client schimband doar id-ul din URL.
/// </summary>
public class AddressRepository : BaseRepository, IAddressRepository
{
    public AddressRepository(RestaurantCarolDbContext context) : base(context)
    {
    }

    public async Task<List<Address>> GetForUserAsync(int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetAdreseByUtilizator");
        command.Parameters.Add(new SqlParameter("@idUtilizator", userId));

        var list = new List<Address>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Address
            {
                Id = reader.GetInt32(reader.GetOrdinal("IdAdresa")),
                UserId = reader.GetInt32(reader.GetOrdinal("IdUtilizator")),
                Text = reader.GetString(reader.GetOrdinal("Adresa")),
                IsDefault = reader.GetBoolean(reader.GetOrdinal("EsteImplicita"))
            });
        }
        return list;
    }

    public async Task<int> AddAsync(int userId, string text, bool isDefault)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "AddAdresa");
        command.Parameters.Add(new SqlParameter("@idUtilizator", userId));
        command.Parameters.Add(new SqlParameter("@adresa", text));
        command.Parameters.Add(new SqlParameter("@esteImplicita", isDefault));
        var idParam = OutputInt("@idAdresa");
        command.Parameters.Add(idParam);

        await command.ExecuteNonQueryAsync();
        return (int)idParam.Value;
    }

    public async Task UpdateAsync(int addressId, int userId, string text)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "ModifyAdresa");
        command.Parameters.Add(new SqlParameter("@idAdresa", addressId));
        command.Parameters.Add(new SqlParameter("@adresa", text));
        command.Parameters.Add(new SqlParameter("@idUtilizator", userId));
        await command.ExecuteNonQueryAsync();
    }

    public async Task SetDefaultAsync(int addressId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "SetAdresaImplicita");
        command.Parameters.Add(new SqlParameter("@idAdresa", addressId));
        command.Parameters.Add(new SqlParameter("@idUtilizator", userId));
        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteAsync(int addressId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "DeleteAdresa");
        command.Parameters.Add(new SqlParameter("@idAdresa", addressId));
        command.Parameters.Add(new SqlParameter("@idUtilizator", userId));
        await command.ExecuteNonQueryAsync();
    }
}
