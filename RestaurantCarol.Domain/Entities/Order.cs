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
    public decimal Discount { get; set; }
    public OrderStatus Status { get; set; }

    /// <summary>Id-ul sesiunii de plata Stripe; null = plata numerar la livrare.</summary>
    public string? PaymentId { get; set; }

    public bool IsPaidOnline => !string.IsNullOrEmpty(PaymentId);

    public string CustomerFirstName { get; set; } = string.Empty;
    public string CustomerLastName { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string DeliveryAddress { get; set; } = string.Empty;

    public List<OrderItem> Items { get; set; } = new();

    /// <summary>
    /// Totalul NU este stocat in baza de date (ar incalca 3NF);
    /// se calculeaza din valorile care sunt stocate.
    /// </summary>
    public decimal Total => FoodCost + DeliveryCost - Discount;

    /// <summary>1 punct de fidelitate pentru fiecare 10 lei (aceeasi regula ca view-ul PuncteFidelitate).</summary>
    public int LoyaltyPoints => Status == OrderStatus.Cancelled ? 0 : (int)Math.Floor(Total / 10);

    public bool IsFinal => Status is OrderStatus.Delivered or OrderStatus.Cancelled;
}
