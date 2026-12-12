using Microsoft.Extensions.Configuration;
using RestaurantCarol.Domain.Interfaces;
using Stripe;
using Stripe.Checkout;

namespace RestaurantCarol.Gateway.Payment;

/// <summary>
/// Plata online prin Stripe Checkout: clientul este trimis pe pagina de plata a Stripe,
/// iar la intoarcere serverul citeste sesiunea direct de la Stripe ca sa verifice plata.
///
/// Cheia secreta se citeste din configurare ("Stripe:SecretKey") si NU se pune in cod/Git:
///   dotnet user-secrets set "Stripe:SecretKey" "sk_test_..." --project RestaurantCarol.API
/// Cu o cheie de test (sk_test_...) nu se misca bani reali; se plateste cu carduri de test
/// (ex: 4242 4242 4242 4242, orice data viitoare, orice CVC).
/// </summary>
public class StripePaymentGateway : IPaymentGateway
{
    private readonly string? _secretKey;

    public StripePaymentGateway(IConfiguration configuration)
    {
        _secretKey = configuration["Stripe:SecretKey"];
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_secretKey);

    private StripeClient Client => IsConfigured
        ? new StripeClient(_secretKey)
        : throw new InvalidOperationException("Cheia Stripe (Stripe:SecretKey) nu este configurata.");

    public async Task<PaymentSession> CreateCheckoutSessionAsync(PaymentRequest request)
    {
        var options = new SessionCreateOptions
        {
            Mode = "payment",
            CustomerEmail = request.CustomerEmail,
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            Metadata = request.Metadata.ToDictionary(kv => kv.Key, kv => kv.Value),
            LineItems = new List<SessionLineItemOptions>
            {
                new()
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = request.Currency,
                        UnitAmount = ToMinorUnits(request.Amount),
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = request.Description
                        }
                    }
                }
            }
        };

        var session = await new SessionService(Client).CreateAsync(options);
        return ToPaymentSession(session);
    }

    public async Task<PaymentSession?> GetSessionAsync(string sessionId)
    {
        try
        {
            var session = await new SessionService(Client).GetAsync(sessionId);
            return ToPaymentSession(session);
        }
        catch (StripeException ex) when (ex.StripeError?.Code == "resource_missing")
        {
            return null;
        }
    }

    public async Task RefundAsync(string sessionId)
    {
        var session = await new SessionService(Client).GetAsync(sessionId);
        if (string.IsNullOrEmpty(session.PaymentIntentId))
            return; // nu s-a platit nimic, nu avem ce returna

        await new RefundService(Client).CreateAsync(new RefundCreateOptions
        {
            PaymentIntent = session.PaymentIntentId
        });
    }

    // Stripe lucreaza cu subdiviziunea monedei: 12,50 lei = 1250 de bani.
    private static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    private static PaymentSession ToPaymentSession(Session session) => new(
        session.Id,
        session.Url,
        IsPaid: session.PaymentStatus == "paid",
        AmountTotal: (session.AmountTotal ?? 0) / 100m,
        Metadata: session.Metadata ?? new Dictionary<string, string>());
}
