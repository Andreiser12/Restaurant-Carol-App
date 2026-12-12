using RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.Shared.DTOs.Orders;

public class OrderDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? EstimatedDelivery { get; set; }
    public OrderStatus Status { get; set; }
    public decimal FoodCost { get; set; }
    public decimal DeliveryCost { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    /// <summary>true = platita online cu cardul (Stripe); false = plata la livrare.</summary>
    public bool PaidOnline { get; set; }
    public int LoyaltyPoints { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string DeliveryAddress { get; set; } = string.Empty;
    public List<OrderItemDto> Items { get; set; } = new();
}

public class OrderItemDto
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
