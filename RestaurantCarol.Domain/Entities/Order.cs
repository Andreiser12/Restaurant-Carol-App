using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Domain.Entities;

public class Order
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public int UserId { get; set; }
    public int? AddressId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? EstimatedDelivery { get; set; }
    public decimal FoodCost { get; set; }
    public decimal DeliveryCost { get; set; }
    /// <summary>The percentage discount plus the value of the loyalty points used.</summary>
    public decimal Discount { get; set; }

    /// <summary>The loyalty points used on this order (their value is included in <see cref="Discount"/>).</summary>
    public int PointsRedeemed { get; set; }

    public OrderStatus Status { get; set; }

    /// <summary>Stripe payment session id; null = cash on delivery.</summary>
    public string? PaymentId { get; set; }

    public bool IsPaidOnline => !string.IsNullOrEmpty(PaymentId);

    public string CustomerFirstName { get; set; } = string.Empty;
    public string CustomerLastName { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string DeliveryAddress { get; set; } = string.Empty;

    public List<OrderItem> Items { get; set; } = new();

    /// <summary>
    /// The total is NOT stored in the database (it would break 3NF);
    /// it is computed from the stored values.
    /// </summary>
    public decimal Total => FoodCost + DeliveryCost - Discount;

    /// <summary>
    /// 1 loyalty point for every 10 RON (the same rule as the LoyaltyPoints view).
    /// They are added to the customer's points when the order is delivered.
    /// </summary>
    public int LoyaltyPoints => Status == OrderStatus.Cancelled ? 0 : (int)Math.Floor(Total / 10);

    public bool IsFinal => Status is OrderStatus.Delivered or OrderStatus.Cancelled;
}
