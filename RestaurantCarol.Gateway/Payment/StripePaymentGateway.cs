using Microsoft.Extensions.Configuration;
using RestaurantCarol.Domain.Interfaces;
using Stripe;
using Stripe.Checkout;

namespace RestaurantCarol.Gateway.Payment;

/// <summary>
/// Online payment through Stripe Checkout: the customer is sent to Stripe's payment page,
/// and on return the server reads the session directly from Stripe to check the payment.
///
/// The secret key is read from the configuration ("Stripe:SecretKey") and is NOT put in code/Git:
///   dotnet user-secrets set "Stripe:SecretKey" "sk_test_..." --project RestaurantCarol.API
/// With a test key (sk_test_...) no real money moves; you pay with test cards
/// (e.g. 4242 4242 4242 4242, any future date, any CVC).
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
        : throw new InvalidOperationException("The Stripe key (Stripe:SecretKey) is not configured.");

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
            return; // nothing was paid, so there is nothing to refund

        await new RefundService(Client).CreateAsync(new RefundCreateOptions
        {
            PaymentIntent = session.PaymentIntentId
        });
    }

    // Stripe works with the currency's minor unit: 12.50 RON = 1250 minor units.
    private static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    private static PaymentSession ToPaymentSession(Session session) => new(
        session.Id,
        session.Url,
        IsPaid: session.PaymentStatus == "paid",
        AmountTotal: (session.AmountTotal ?? 0) / 100m,
        Metadata: session.Metadata ?? new Dictionary<string, string>());
}
