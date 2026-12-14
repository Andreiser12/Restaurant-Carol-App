namespace RestaurantCarol.Application.Settings;

/// <summary>
/// The business rules, read from appsettings.json (the "Orders" section).
/// The default values match the original rules of the restaurant.
/// </summary>
public class OrderSettings
{
    public const string SectionName = "Orders";

    /// <summary>The discount percentage (for a loyal customer or a large order).</summary>
    public decimal DiscountPercent { get; set; } = 5;

    /// <summary>The food value from which the discount is granted.</summary>
    public decimal LargeOrderThreshold { get; set; } = 200;

    /// <summary>Loyal customer = at least this many DELIVERED orders in the last LoyalCustomerIntervalDays days.</summary>
    public int LoyalCustomerOrderCount { get; set; } = 3;

    /// <summary>The interval, in days, for the loyal customer rule.</summary>
    public int LoyalCustomerIntervalDays { get; set; } = 30;

    /// <summary>Above this amount (after the discount) delivery is free.</summary>
    public decimal FreeDeliveryThreshold { get; set; } = 100;

    public decimal DeliveryCost { get; set; } = 15;

    public int EstimatedDeliveryMinutes { get; set; } = 60;

    public int LowStockThreshold { get; set; } = 500;

    /// <summary>The value in RON of one loyalty point when it is used at checkout.</summary>
    public decimal PointValue { get; set; } = 0.5m;

    /// <summary>The customer can use their points only when they have at least this many.</summary>
    public int MinPointsToRedeem { get; set; } = 50;
}
