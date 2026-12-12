using System;

namespace RestaurantCarol.Infrastructure.ResponseHandling;

/// <summary>
/// The Envelope pattern: EVERY response of the API has the same shape, so the client always knows
/// where to look for the data and where for the error:
///   success: { "result": { ...data... }, "errorMessage": null,      "timeGenerated": "..." }
///   error:   { "result": null,           "errorMessage": "Why...", "timeGenerated": "..." }
/// The HTTP status code still says what happened (200, 400, 404, 500...).
/// </summary>
public class Envelope<T>
{
    /// <summary>The requested data (null on error).</summary>
    public T? Result { get; }

    /// <summary>A message for the user when the request failed (null on success).</summary>
    public string? ErrorMessage { get; }

    /// <summary>When the server produced the response (UTC).</summary>
    public DateTime TimeGenerated { get; }

    protected internal Envelope(T? result, string? errorMessage)
    {
        Result = result;
        ErrorMessage = errorMessage;
        TimeGenerated = DateTime.UtcNow;
    }
}

/// <summary>An envelope without data (e.g. after a delete, or for an error); also holds the factory methods.</summary>
public class Envelope : Envelope<string>
{
    protected Envelope(string? errorMessage) : base(null, errorMessage)
    {
    }

    public static Envelope<T> Ok<T>(T result) => new(result, null);
    public static Envelope Ok() => new(null);
    public static Envelope Error(string errorMessage) => new(errorMessage);
    public static Envelope<T> Error<T>(string errorMessage) => new(default, errorMessage);
}
