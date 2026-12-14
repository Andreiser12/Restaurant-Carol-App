using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Client.Services;

/// <summary>
/// The menu administration operations (manager only).
/// Kept apart from IMenuHttpClient (public menu reading): a page for
/// guests does not need, and does not get, delete methods.
/// </summary>
public interface IDishAdminHttpClient
{
    Task<ApiResult<CategoryDto>> AddCategoryAsync(CategoryCreateRequest request);
    Task<ApiResult<DishDto>> AddDishAsync(DishUpsertRequest request);
    Task<ApiResult<DishDto>> UpdateDishAsync(int dishId, DishUpsertRequest request);
    Task<ApiResult<object>> DeleteDishAsync(int dishId);
    Task<ApiResult<List<DishDto>>> GetLowStockDishesAsync();
    Task<ApiResult<ImageUploadResult>> UploadImageAsync(Stream content, string fileName, string contentType);
}
