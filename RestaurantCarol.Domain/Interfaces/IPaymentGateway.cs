namespace RestaurantCarol.Domain.Interfaces;

/// <summary>
/// The online payment processor. The application depends only on this interface;
/// the concrete implementation (Stripe) is in the Gateway layer.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>false if the secret key is missing from the configuration (online payment is unavailable).</summary>
    bool IsConfigured { get; }

    /// <summary>Creates a payment page hosted by the processor and returns its address.</summary>
    Task<PaymentSession> CreateCheckoutSessionAsync(PaymentRequest request);

    /// <summary>Reads the state of a session directly from the processor (the source of truth, not the browser).</summary>
    Task<PaymentSession?> GetSessionAsync(string sessionId);

    /// <summary>Fully refunds a paid session (e.g. the order could not be created).</summary>
    Task RefundAsync(string sessionId);
}

/// <param name="Amount">The amount to pay, in RON.</param>
/// <param name="Metadata">Own data saved on the session and read back on confirmation.</param>
public record PaymentRequest(
    decimal Amount,
    string Currency,
    string Description,
    string CustomerEmail,
    string SuccessUrl,
    string CancelUrl,
    IReadOnlyDictionary<string, string> Metadata);

/// <param name="AmountTotal">The amount paid, in RON.</param>
public record PaymentSession(
    string Id,
    string? Url,
    bool IsPaid,
    decimal AmountTotal,
    IReadOnlyDictionary<string, string> Metadata);
