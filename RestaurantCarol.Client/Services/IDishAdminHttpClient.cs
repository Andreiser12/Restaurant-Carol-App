using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Client.Services;

/// <summary>
/// Operatiile de administrare a meniului (doar bucatar si manager).
/// Separata de IMenuHttpClient (citirea publica a meniului): o pagina pentru
/// oaspeti nu are nevoie si nu primeste metode de stergere.
/// </summary>
public interface IDishAdminHttpClient
{
    Task<ApiResult<DishDto>> AddDishAsync(DishUpsertRequest request);
    Task<ApiResult<DishDto>> UpdateDishAsync(int dishId, DishUpsertRequest request);
    Task<ApiResult<object>> DeleteDishAsync(int dishId);
    Task<ApiResult<List<DishDto>>> GetLowStockDishesAsync();
    Task<ApiResult<ImageUploadResult>> UploadImageAsync(Stream content, string fileName, string contentType);
}
