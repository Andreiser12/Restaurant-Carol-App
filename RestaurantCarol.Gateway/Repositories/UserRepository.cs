using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Mapping;
using RestaurantCarol.Persistence;

namespace RestaurantCarol.Gateway.Repositories;

public class UserRepository : BaseRepository, IUserRepository
{
    public UserRepository(RestaurantCarolDbContext context) : base(context)
    {
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetUtilizatorByEmail");
        command.Parameters.Add(new SqlParameter("@email", email.Trim()));

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetUtilizatorById");
        command.Parameters.Add(new SqlParameter("@idUtilizator", id));

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "CheckEmailExists");
        command.Parameters.Add(new SqlParameter("@email", email.Trim()));

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<int> CreateUserAsync(User user)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "AddUtilizator");
        command.Parameters.Add(new SqlParameter("@nume", user.LastName));
        command.Parameters.Add(new SqlParameter("@prenume", user.FirstName));
        command.Parameters.Add(new SqlParameter("@email", user.Email));
        command.Parameters.Add(new SqlParameter("@telefon", DbValue(user.PhoneNumber)));
        command.Parameters.Add(new SqlParameter("@parolaHash", user.PasswordHash));
        command.Parameters.Add(new SqlParameter("@rol", DbEnumMapper.ToDb(user.Role)));
        var idParam = OutputInt("@idUtilizator");
        command.Parameters.Add(idParam);

        await command.ExecuteNonQueryAsync();
        return (int)idParam.Value;
    }

    private static User MapUser(SqlDataReader reader) => new()
    {
        Id = reader.GetInt32(reader.GetOrdinal("IdUtilizator")),
        LastName = reader.GetString(reader.GetOrdinal("Nume")),
        FirstName = reader.GetString(reader.GetOrdinal("Prenume")),
        Email = reader.GetString(reader.GetOrdinal("Email")),
        PhoneNumber = reader.GetNullableString("Telefon"),
        PasswordHash = reader.GetString(reader.GetOrdinal("ParolaHash")),
        Role = DbEnumMapper.ToUserRole(reader.GetString(reader.GetOrdinal("Rol"))),
        LoyaltyPoints = reader.GetInt32(reader.GetOrdinal("Puncte"))
    };
}
