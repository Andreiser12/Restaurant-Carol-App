using Microsoft.Data.SqlClient;

namespace RestaurantCarol.Gateway.Mapping;

/// <summary>
/// Metode ajutatoare pentru citirea coloanelor care pot fi NULL.
/// In SQL, NULL inseamna "lipsa valorii"; in C# ii corespunde null pentru
/// tipurile referinta (string) si Nullable&lt;T&gt; (int?, decimal?) pentru tipurile valoare.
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
