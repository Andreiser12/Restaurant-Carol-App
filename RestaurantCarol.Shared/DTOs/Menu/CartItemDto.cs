namespace RestaurantCarol.Shared.DTOs.Menu;

public class CartItemDto
{
    public int DishId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; } = 1;

    /// <summary>The portions in stock when the dish was added / last opened (null = unknown, e.g. an old saved cart).</summary>
    public int? AvailablePortions { get; set; }
    public string? ImagePath { get; set; }
    public decimal Subtotal => Price * Quantity;
}
