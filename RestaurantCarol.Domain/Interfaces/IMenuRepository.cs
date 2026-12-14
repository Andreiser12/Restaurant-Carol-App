using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Domain.Interfaces;

public interface IMenuRepository
{
    Task<List<Category>> GetCategoriesAsync(CategoryType? type = null);
    /// <returns>The id of the new category.</returns>
    Task<int> AddCategoryAsync(Category category);
    Task<List<Dish>> GetDishesAsync(int? categoryId = null, string? search = null, List<int>? excludedAllergenIds = null);
    Task<List<Dish>> GetPopularDishesAsync(int top = 3);
    Task<Dish?> GetDishByIdAsync(int id);
    Task<List<Allergen>> GetAllergensAsync();

    Task<bool> IsDishNameTakenAsync(string name, int excludeDishId);
    Task<int> AddDishAsync(Dish dish);
    Task UpdateDishAsync(Dish dish);
    /// <returns>The photo path of the deleted dish (or null).</returns>
    Task<string?> DeleteDishAsync(int id);
    Task<List<Dish>> GetLowStockDishesAsync(int threshold);
}
