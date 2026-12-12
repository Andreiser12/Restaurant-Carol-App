namespace RestaurantCarol.Domain.Entities;

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? DishId { get; set; }
    public int? MenuId { get; set; }
    public int Quantity { get; set; }
    public string Name { get; set; } = string.Empty;
}
