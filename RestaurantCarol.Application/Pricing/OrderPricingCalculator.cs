using RestaurantCarol.Application.Settings;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.Application.Pricing;

/// <summary>
/// Computes the costs of an order. It is a "pure" class: it does not access the database
/// and does not depend on the current time, so the same input always gives the same result
/// (easy to check and to test).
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
            throw new ArgumentOutOfRangeException(nameof(foodCost), "The cost cannot be negative.");

        bool isLargeOrder = foodCost >= _settings.LargeOrderThreshold;

        // Both discounts have the same percentage, so they do not add up: it is applied only once.
        decimal discount = 0;
        string? reason = null;
        if (isLoyalCustomer || isLargeOrder)
        {
            // Round to 2 decimals, the same way SQL Server does when saving
            // into a DECIMAL(10,2) column; this way the C# total matches the database total.
            discount = Math.Round(foodCost * _settings.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);
            reason = isLoyalCustomer
                ? $"Loyal customer ({_settings.DiscountPercent}%)"
                : $"Order over {_settings.LargeOrderThreshold:0} RON ({_settings.DiscountPercent}%)";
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
