namespace RestaurantCarol.Domain.Interfaces;

/// <summary>
/// Procesatorul de plati online. Aplicatia depinde doar de aceasta interfata;
/// implementarea concreta (Stripe) se afla in stratul Gateway.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>false daca lipseste cheia secreta din configurare (plata online e indisponibila).</summary>
    bool IsConfigured { get; }

    /// <summary>Creeaza o pagina de plata gazduita de procesator si intoarce adresa ei.</summary>
    Task<PaymentSession> CreateCheckoutSessionAsync(PaymentRequest request);

    /// <summary>Citeste starea unei sesiuni direct de la procesator (sursa de adevar, nu browserul).</summary>
    Task<PaymentSession?> GetSessionAsync(string sessionId);

    /// <summary>Returneaza integral banii pentru o sesiune platita (ex: comanda nu a mai putut fi creata).</summary>
    Task RefundAsync(string sessionId);
}

/// <param name="Amount">Suma de plata, in lei.</param>
/// <param name="Metadata">Date proprii salvate pe sesiune si citite inapoi la confirmare.</param>
public record PaymentRequest(
    decimal Amount,
    string Currency,
    string Description,
    string CustomerEmail,
    string SuccessUrl,
    string CancelUrl,
    IReadOnlyDictionary<string, string> Metadata);

/// <param name="AmountTotal">Suma platita, in lei.</param>
public record PaymentSession(
    string Id,
    string? Url,
    bool IsPaid,
    decimal AmountTotal,
    IReadOnlyDictionary<string, string> Metadata);
