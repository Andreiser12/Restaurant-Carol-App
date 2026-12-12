using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Client.Services;

public class DishAdminHttpClient : ApiClientBase, IDishAdminHttpClient
{
    public DishAdminHttpClient(HttpClient http, AuthenticationStateProvider auth) : base(http, auth) { }

    public Task<ApiResult<DishDto>> AddDishAsync(DishUpsertRequest request) =>
        PostAsync<DishDto>("api/menu/dishes", request);

    public Task<ApiResult<DishDto>> UpdateDishAsync(int dishId, DishUpsertRequest request) =>
        PutAsync<DishDto>($"api/menu/dishes/{dishId}", request);

    public Task<ApiResult<object>> DeleteDishAsync(int dishId) =>
        DeleteAsync<object>($"api/menu/dishes/{dishId}");

    public Task<ApiResult<List<DishDto>>> GetLowStockDishesAsync() =>
        GetAsync<List<DishDto>>("api/menu/dishes/low-stock");
}
