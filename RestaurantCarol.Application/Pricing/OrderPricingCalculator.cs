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

    /// <summary>"Use all my points": the most points that can be used on the order are used.</summary>
    public const int AllPoints = int.MaxValue;

    /// <param name="foodCost">The value of the dishes, at the menu prices.</param>
    /// <param name="isLoyalCustomer">The customer has enough recent delivered orders for the discount.</param>
    /// <param name="availablePoints">The customer's loyalty points.</param>
    /// <param name="pointsRequested">How many points to use: 0 = none (Redeem not pressed), <see cref="AllPoints"/> = as many as possible.</param>
    public OrderQuoteDto Calculate(decimal foodCost, bool isLoyalCustomer, int availablePoints = 0, int pointsRequested = 0)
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

        // Delivery is decided BEFORE the points: using points never adds a delivery cost.
        decimal deliveryCost = afterDiscount >= _settings.FreeDeliveryThreshold ? 0 : _settings.DeliveryCost;

        // Loyalty points: only from MinPointsToRedeem up, and at most the value of the food
        // (the delivery is still paid; the points that are not needed stay in the account).
        bool canRedeem = availablePoints >= _settings.MinPointsToRedeem && _settings.PointValue > 0;
        int pointsUsed = 0;
        if (canRedeem && pointsRequested > 0)
        {
            int maxForThisOrder = (int)Math.Floor(afterDiscount / _settings.PointValue);
            pointsUsed = Math.Min(Math.Min(pointsRequested, availablePoints), maxForThisOrder);
        }
        decimal pointsDiscount = pointsUsed * _settings.PointValue;

        decimal total = afterDiscount - pointsDiscount + deliveryCost;

        return new OrderQuoteDto
        {
            FoodCost = foodCost,
            Discount = discount,
            DiscountReason = reason,
            DeliveryCost = deliveryCost,
            Total = total,
            PointsToEarn = (int)Math.Floor(total / 10),
            AvailablePoints = availablePoints,
            CanRedeem = canRedeem,
            MinPointsToRedeem = _settings.MinPointsToRedeem,
            PointValue = _settings.PointValue,
            PointsRedeemed = pointsUsed,
            PointsDiscount = pointsDiscount
        };
    }
}
