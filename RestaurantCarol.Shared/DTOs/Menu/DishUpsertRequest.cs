using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Shared.DTOs.Menu;

/// <summary>
/// The data for adding / editing a dish.
/// The same validation attributes run in the browser (EditForm) and on the server (ModelState).
/// </summary>
public class DishUpsertRequest
{
    [Required(ErrorMessage = "The name is required.")]
    [StringLength(200, ErrorMessage = "The name can have at most 200 characters.")]
    [NoHtml(ErrorMessage = "The name cannot contain the characters < or >.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 100000, ErrorMessage = "The price must be between 0.01 and 100000 RON.")]
    public decimal Price { get; set; }

    [Range(1, 100000, ErrorMessage = "The portion must be between 1 and 100000 g/ml.")]
    public int PortionSize { get; set; }

    [Range(0, 10000000, ErrorMessage = "The stock must be between 0 and 10000000 g/ml.")]
    public int TotalStock { get; set; }

    [StringLength(2000, ErrorMessage = "The description can have at most 2000 characters.")]
    [NoHtml(ErrorMessage = "The description cannot contain the characters < or >.")]
    public string? Description { get; set; }

    [Range(0, 100000, ErrorMessage = "Calories cannot be negative.")]
    public int? Calories { get; set; }

    [Range(0, 999.99, ErrorMessage = "The value must be between 0 and 999.99.")]
    public decimal? Fats { get; set; }

    [Range(0, 999.99, ErrorMessage = "The value must be between 0 and 999.99.")]
    public decimal? Carbohydrates { get; set; }

    [Range(0, 999.99, ErrorMessage = "The value must be between 0 and 999.99.")]
    public decimal? Proteins { get; set; }

    [Range(0, 999.99, ErrorMessage = "The value must be between 0 and 999.99.")]
    public decimal? Salt { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a category.")]
    public int CategoryId { get; set; }

    /// <summary>
    /// The name of an image from the images folder (e.g. "pizza.png"), of an uploaded image
    /// (e.g. "upload-3f2a....png", returned by POST api/menu/dishes/image) or null.
    /// The regular expression accepts only a simple file name: no "/" or "..",
    /// so a file from another folder cannot be referenced.
    /// </summary>
    [RegularExpression(@"^[a-zA-Z0-9_\-]{1,100}\.(png|jpg|jpeg|webp)$",
        ErrorMessage = "The image must be a .png/.jpg/.jpeg/.webp file name.")]
    public string? ImageFileName { get; set; }

    public List<int> AllergenIds { get; set; } = new();
}
