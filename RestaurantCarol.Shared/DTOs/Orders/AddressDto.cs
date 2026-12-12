namespace RestaurantCarol.Shared.DTOs.Orders;

public class AddressDto
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}
