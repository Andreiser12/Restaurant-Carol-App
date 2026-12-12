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

    /// <summary>
    /// Runs a database call and replaces the SQL errors that <paramref name="translate"/> knows
    /// (the THROW 51000... of our procedures, constraint violations) with business exceptions
    /// from the Domain layer. That way the layers above never see SqlException (they do not depend on SQL Server).
    /// An error that is not translated (translate returns null) goes up unchanged.
    /// </summary>
    protected static async Task<T> TranslateErrorsAsync<T>(Func<Task<T>> call, Func<SqlException, Exception?> translate)
    {
        try
        {
            return await call();
        }
        catch (SqlException ex)
        {
            var translated = translate(ex);
            if (translated is null)
                throw; // "throw;" without a variable keeps the original stack trace of the error
            throw translated;
        }
    }
}
