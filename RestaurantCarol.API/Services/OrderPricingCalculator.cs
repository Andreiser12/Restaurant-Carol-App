using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Services;

/// <summary>
/// Calculul costurilor unei comenzi. Este o clasa "pura": nu acceseaza baza de date
/// si nu depinde de ora curenta, deci acelasi input da mereu acelasi rezultat
/// (usor de verificat si de testat).
/// </summary>
public class OrderPricingCalculator
{
    private readonly OrderSettings _settings;

    public OrderPricingCalculator(OrderSettings settings)
    {
        _settings = settings;
    }

    public OrderQuoteDto Calculate(decimal foodCost, bool isLoyalCustomer)
    {
        if (foodCost < 0)
            throw new ArgumentOutOfRangeException(nameof(foodCost), "Costul nu poate fi negativ.");

        bool isLargeOrder = foodCost >= _settings.LargeOrderThreshold;

        // Ambele reduceri au acelasi procent, deci nu se cumuleaza: se aplica o singura data.
        decimal discount = 0;
        string? reason = null;
        if (isLoyalCustomer || isLargeOrder)
        {
            // Rotunjim la 2 zecimale (bani), la fel cum ar face SQL Server la salvarea
            // intr-o coloana DECIMAL(10,2); astfel totalul din C# coincide cu cel din baza de date.
            discount = Math.Round(foodCost * _settings.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);
            reason = isLoyalCustomer
                ? $"Client fidel ({_settings.DiscountPercent}%)"
                : $"Comanda de peste {_settings.LargeOrderThreshold:0} lei ({_settings.DiscountPercent}%)";
        }

        decimal afterDiscount = foodCost - discount;
        decimal deliveryCost = afterDiscount >= _settings.FreeDeliveryThreshold ? 0 : _settings.DeliveryCost;
        decimal total = afterDiscount + deliveryCost;

        return new OrderQuoteDto
        {
            FoodCost = foodCost,
            Discount = discount,
            DiscountReason = reason,
            DeliveryCost = deliveryCost,
            Total = total,
            PointsToEarn = (int)Math.Floor(total / 10)
        };
    }
}
