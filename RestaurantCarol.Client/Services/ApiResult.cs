namespace RestaurantCarol.Client.Services;

/// <summary>
/// The result of an API call: either Data (success) or Error (a message for the user).
/// Pages no longer catch HTTP exceptions: they only check Success and show Error.
/// </summary>
public sealed class ApiResult<T>
{
    public bool Success { get; private init; }
    public T? Data { get; private init; }
    public string? Error { get; private init; }

    public static ApiResult<T> Ok(T? data) => new() { Success = true, Data = data };
    public static ApiResult<T> Fail(string error) => new() { Success = false, Error = error };
}
