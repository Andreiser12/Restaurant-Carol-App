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
        await using var command = Procedure(connection, "GetUserByEmail");
        command.Parameters.Add(new SqlParameter("@email", email.Trim()));

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetUserById");
        command.Parameters.Add(new SqlParameter("@userId", id));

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
        await using var command = Procedure(connection, "AddUser");
        command.Parameters.Add(new SqlParameter("@lastName", user.LastName));
        command.Parameters.Add(new SqlParameter("@firstName", user.FirstName));
        command.Parameters.Add(new SqlParameter("@email", user.Email));
        command.Parameters.Add(new SqlParameter("@phone", DbValue(user.PhoneNumber)));
        command.Parameters.Add(new SqlParameter("@passwordHash", user.PasswordHash));
        command.Parameters.Add(new SqlParameter("@role", DbEnumMapper.ToDb(user.Role)));
        var idParam = OutputInt("@userId");
        command.Parameters.Add(idParam);

        await command.ExecuteNonQueryAsync();
        return (int)idParam.Value;
    }

    private static User MapUser(SqlDataReader reader) => new()
    {
        Id = reader.GetInt32(reader.GetOrdinal("UserId")),
        LastName = reader.GetString(reader.GetOrdinal("LastName")),
        FirstName = reader.GetString(reader.GetOrdinal("FirstName")),
        Email = reader.GetString(reader.GetOrdinal("Email")),
        PhoneNumber = reader.GetNullableString("Phone"),
        PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
        Role = DbEnumMapper.ToUserRole(reader.GetString(reader.GetOrdinal("Role"))),
        LoyaltyPoints = reader.GetInt32(reader.GetOrdinal("Points"))
    };
}
