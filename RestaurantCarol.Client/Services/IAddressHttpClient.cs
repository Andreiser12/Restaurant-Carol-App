using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.Client.Services;

public interface IAddressHttpClient
{
    Task<ApiResult<List<AddressDto>>> GetMyAddressesAsync();
    Task<ApiResult<AddressDto>> AddAsync(AddressRequest request);
    Task<ApiResult<AddressDto>> UpdateAsync(int addressId, AddressRequest request);
    Task<ApiResult<object>> SetDefaultAsync(int addressId);
    Task<ApiResult<object>> DeleteAsync(int addressId);
}
