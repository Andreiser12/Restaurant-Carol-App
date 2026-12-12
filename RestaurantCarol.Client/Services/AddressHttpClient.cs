using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.Client.Services;

public class AddressHttpClient : ApiClientBase, IAddressHttpClient
{
    public AddressHttpClient(HttpClient http, AuthenticationStateProvider auth) : base(http, auth) { }

    public Task<ApiResult<List<AddressDto>>> GetMyAddressesAsync() =>
        GetAsync<List<AddressDto>>("api/addresses");

    public Task<ApiResult<AddressDto>> AddAsync(AddressRequest request) =>
        PostAsync<AddressDto>("api/addresses", request);

    public Task<ApiResult<AddressDto>> UpdateAsync(int addressId, AddressRequest request) =>
        PutAsync<AddressDto>($"api/addresses/{addressId}", request);

    // the API answers with an empty envelope: there is no data to return, only success / error
    public Task<ApiResult<object>> SetDefaultAsync(int addressId) =>
        PutAsync<object>($"api/addresses/{addressId}/default");

    public Task<ApiResult<object>> DeleteAsync(int addressId) =>
        DeleteAsync<object>($"api/addresses/{addressId}");
}
