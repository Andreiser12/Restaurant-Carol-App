using System.Text.Json.Serialization;

namespace RestaurantCarol.Shared.DTOs.Menu;

public class DishDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int PortionSize { get; set; }
    /// <summary>The stock in grams / ml (an order takes PortionSize x quantity from it).</summary>
    public int TotalStock { get; set; }

    /// <summary>How many portions can still be ordered right now: the stock divided by the portion size.</summary>
    [JsonIgnore]
    public int AvailablePortions => PortionSize > 0 ? Math.Max(TotalStock, 0) / PortionSize : 0;
    public string? Description { get; set; }
    public int? Calories { get; set; }
    public decimal? Fats { get; set; }
    public decimal? Carbohydrates { get; set; }
    public decimal? Proteins { get; set; }
    public decimal? Salt { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public List<int> AllergenIds { get; set; } = new();
    public List<AllergenDto> Allergens { get; set; } = new();
}
