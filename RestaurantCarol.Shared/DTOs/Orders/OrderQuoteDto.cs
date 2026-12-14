namespace RestaurantCarol.Shared.DTOs.Orders;

/// <summary>The costs computed by the server before the order is placed.</summary>
public class OrderQuoteDto
{
    public decimal FoodCost { get; set; }
    public decimal Discount { get; set; }
    public string? DiscountReason { get; set; }
    public decimal DeliveryCost { get; set; }
    public decimal Total { get; set; }
    public int PointsToEarn { get; set; }

    /// <summary>The customer's loyalty points before this order.</summary>
    public int AvailablePoints { get; set; }

    /// <summary>The customer has enough points to use them (at least <see cref="MinPointsToRedeem"/>).</summary>
    public bool CanRedeem { get; set; }

    public int MinPointsToRedeem { get; set; }

    /// <summary>The value in RON of one point.</summary>
    public decimal PointValue { get; set; }

    /// <summary>The points used on this order (0 = the customer did not press Redeem).</summary>
    public int PointsRedeemed { get; set; }

    /// <summary>The value of the used points, taken from the price.</summary>
    public decimal PointsDiscount { get; set; }
}
