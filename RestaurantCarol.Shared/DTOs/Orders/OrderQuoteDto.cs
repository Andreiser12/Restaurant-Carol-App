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
}
