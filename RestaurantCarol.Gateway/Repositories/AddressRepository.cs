using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Persistence;

namespace RestaurantCarol.Gateway.Repositories;

/// <summary>
/// Every operation also receives the user id: the stored procedures check
/// that the address belongs to the user (otherwise they throw error 51004), so a customer cannot
/// change another customer's addresses just by changing the id in the URL.
/// </summary>
public class AddressRepository : BaseRepository, IAddressRepository
{
    public AddressRepository(RestaurantCarolDbContext context) : base(context)
    {
    }

    public async Task<List<Address>> GetForUserAsync(int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetAddressesByUser");
        command.Parameters.Add(new SqlParameter("@userId", userId));

        var list = new List<Address>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Address
            {
                Id = reader.GetInt32(reader.GetOrdinal("AddressId")),
                UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                Text = reader.GetString(reader.GetOrdinal("Address")),
                IsDefault = reader.GetBoolean(reader.GetOrdinal("IsDefault"))
            });
        }
        return list;
    }

    public async Task<int> AddAsync(int userId, string text, bool isDefault)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "AddAddress");
        command.Parameters.Add(new SqlParameter("@userId", userId));
        command.Parameters.Add(new SqlParameter("@address", text));
        command.Parameters.Add(new SqlParameter("@isDefault", isDefault));
        var idParam = OutputInt("@addressId");
        command.Parameters.Add(idParam);

        await command.ExecuteNonQueryAsync();
        return (int)idParam.Value;
    }

    public async Task UpdateAsync(int addressId, int userId, string text)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "ModifyAddress");
        command.Parameters.Add(new SqlParameter("@addressId", addressId));
        command.Parameters.Add(new SqlParameter("@address", text));
        command.Parameters.Add(new SqlParameter("@userId", userId));
        await command.ExecuteNonQueryAsync();
    }

    public async Task SetDefaultAsync(int addressId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "SetDefaultAddress");
        command.Parameters.Add(new SqlParameter("@addressId", addressId));
        command.Parameters.Add(new SqlParameter("@userId", userId));
        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteAsync(int addressId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "DeleteAddress");
        command.Parameters.Add(new SqlParameter("@addressId", addressId));
        command.Parameters.Add(new SqlParameter("@userId", userId));
        await command.ExecuteNonQueryAsync();
    }
}
