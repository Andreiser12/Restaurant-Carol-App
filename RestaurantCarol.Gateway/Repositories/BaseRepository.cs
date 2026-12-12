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
    /// Creeaza si deschide o conexiune. Conexiunea nu se deschide fizic de fiecare
    /// data: ADO.NET o ia din "connection pool" si o intoarce acolo la Dispose()
    /// (de aceea apelantul foloseste "await using").
    /// </summary>
    protected async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = _context.CreateConnection();
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Pregateste apelul unei proceduri stocate.</summary>
    protected static SqlCommand Procedure(SqlConnection connection, string procedureName) =>
        new(procedureName, connection) { CommandType = CommandType.StoredProcedure };

    /// <summary>Construieste un parametru de tip tabel (dbo.IdAlergenType etc.).</summary>
    protected static SqlParameter TableParameter(string name, string typeName, DataTable table) =>
        new(name, SqlDbType.Structured) { TypeName = typeName, Value = table };

    protected static SqlParameter OutputInt(string name) =>
        new(name, SqlDbType.Int) { Direction = ParameterDirection.Output };

    /// <summary>C# null -> SQL NULL (DBNull.Value).</summary>
    protected static object DbValue(object? value) => value ?? DBNull.Value;
}
