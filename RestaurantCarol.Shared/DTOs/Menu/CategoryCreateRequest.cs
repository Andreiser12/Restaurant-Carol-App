using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Enums;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Shared.DTOs.Menu;

/// <summary>
/// A new menu category (manager, Menu management page).
/// The same validation attributes run in the browser (EditForm) and on the server (ModelState).
/// </summary>
public class CategoryCreateRequest
{
    [Required(ErrorMessage = "The name is required.")]
    [StringLength(100, ErrorMessage = "The name can have at most 100 characters.")]
    [NoHtml(ErrorMessage = "The name cannot contain the characters < or >.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Food or Drinks: the section of the menu where the category appears.</summary>
    [EnumDataType(typeof(CategoryType), ErrorMessage = "The type must be Food or Drinks.")]
    public CategoryType Type { get; set; } = CategoryType.Food;
}
