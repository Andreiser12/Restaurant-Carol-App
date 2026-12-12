using Microsoft.Data.SqlClient;

namespace RestaurantCarol.Gateway.Mapping;

/// <summary>
/// Helper methods for reading columns that can be NULL.
/// In SQL, NULL means "no value"; in C# it corresponds to null for
/// reference types (string) and Nullable&lt;T&gt; (int?, decimal?) for value types.
/// </summary>
internal static class SqlReaderExtensions
{
    public static string? GetNullableString(this SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetString(i);
    }

    public static int? GetNullableInt(this SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetInt32(i);
    }

    public static decimal? GetNullableDecimal(this SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetDecimal(i);
    }

    public static DateTime? GetNullableDateTime(this SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetDateTime(i);
    }

    public static bool HasColumn(this SqlDataReader reader, string column)
    {
        for (int i = 0; i < reader.FieldCount; i++)
        {
            if (string.Equals(reader.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
