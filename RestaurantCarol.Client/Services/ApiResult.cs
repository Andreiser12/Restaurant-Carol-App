namespace RestaurantCarol.Client.Services;

/// <summary>
/// Rezultatul unui apel catre API: ori Data (reusita), ori Error (mesaj pentru utilizator).
/// Paginile nu mai prind exceptii HTTP: verifica doar Success si afiseaza Error.
/// </summary>
public sealed class ApiResult<T>
{
    public bool Success { get; private init; }
    public T? Data { get; private init; }
    public string? Error { get; private init; }

    public static ApiResult<T> Ok(T? data) => new() { Success = true, Data = data };
    public static ApiResult<T> Fail(string error) => new() { Success = false, Error = error };
}
