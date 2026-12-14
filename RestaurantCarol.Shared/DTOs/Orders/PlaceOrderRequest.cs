using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.DTOs.Orders;

/// <summary>
/// The client sends ONLY which items it wants and in what quantity.
/// Prices, discount and delivery are computed on the server, from the database:
/// a price coming from the browser could be changed by anyone.
/// </summary>
public class PlaceOrderRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a delivery address.")]
    public int AddressId { get; set; }

    [Required]
    [MinLength(1, ErrorMessage = "The cart is empty.")]
    [MaxLength(50, ErrorMessage = "An order can have at most 50 different items.")]
    public List<OrderItemRequest> Items { get; set; } = new();

    /// <summary>The customer pressed Redeem: the server uses their loyalty points (how many is decided by the server).</summary>
    public bool RedeemPoints { get; set; }
}

public class OrderItemRequest
{
    [Range(1, int.MaxValue)]
    public int DishId { get; set; }

    [Range(1, 50, ErrorMessage = "The quantity must be between 1 and 50.")]
    public int Quantity { get; set; }
}
