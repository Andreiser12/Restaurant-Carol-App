using System.Data;
using Microsoft.Data.SqlClient;
using RestaurantCarol.Persistence;

namespace RestaurantCarol.Gateway.Repositories;

public abstract class BaseRepository
{
    protected readonly RestaurantCarolDbContext _context;

    protected BaseRepository(RestaurantCarolDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Creates and opens a connection. The connection is not physically opened every
    /// time: ADO.NET takes it from the "connection pool" and returns it there on Dispose()
    /// (that is why the caller uses "await using").
    /// </summary>
    protected async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = _context.CreateConnection();
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Prepares a stored procedure call.</summary>
    protected static SqlCommand Procedure(SqlConnection connection, string procedureName) =>
        new(procedureName, connection) { CommandType = CommandType.StoredProcedure };

    /// <summary>Builds a table-valued parameter (dbo.AllergenIdType etc.).</summary>
    protected static SqlParameter TableParameter(string name, string typeName, DataTable table) =>
        new(name, SqlDbType.Structured) { TypeName = typeName, Value = table };

    protected static SqlParameter OutputInt(string name) =>
        new(name, SqlDbType.Int) { Direction = ParameterDirection.Output };

    /// <summary>C# null -> SQL NULL (DBNull.Value).</summary>
    protected static object DbValue(object? value) => value ?? DBNull.Value;
}
