using Microsoft.Data.SqlClient;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Services;

public class AddressService
{
    private const int MaxAddressesPerUser = 10;
    private readonly IAddressRepository _addressRepository;

    public AddressService(IAddressRepository addressRepository)
    {
        _addressRepository = addressRepository;
    }

    public async Task<List<AddressDto>> GetForUserAsync(int userId) =>
        (await _addressRepository.GetForUserAsync(userId)).Select(DtoMapper.ToDto).ToList();

    public async Task<AddressDto> AddAsync(int userId, AddressRequest request)
    {
        var existing = await _addressRepository.GetForUserAsync(userId);
        if (existing.Count >= MaxAddressesPerUser)
            throw new ValidationBadRequestException($"You can have at most {MaxAddressesPerUser} addresses.");

        int id = await _addressRepository.AddAsync(userId, request.Text.Trim(), request.IsDefault);
        return await GetOwnedAsync(userId, id);
    }

    public async Task<AddressDto> UpdateAsync(int userId, int addressId, AddressRequest request)
    {
        await RunAsync(() => _addressRepository.UpdateAsync(addressId, userId, request.Text.Trim()));
        if (request.IsDefault)
            await RunAsync(() => _addressRepository.SetDefaultAsync(addressId, userId));
        return await GetOwnedAsync(userId, addressId);
    }

    public Task SetDefaultAsync(int userId, int addressId) =>
        RunAsync(() => _addressRepository.SetDefaultAsync(addressId, userId));

    public Task DeleteAsync(int userId, int addressId) =>
        RunAsync(() => _addressRepository.DeleteAsync(addressId, userId));

    private async Task<AddressDto> GetOwnedAsync(int userId, int addressId)
    {
        var address = (await _addressRepository.GetForUserAsync(userId)).FirstOrDefault(a => a.Id == addressId)
            ?? throw new ItemNotFoundException("The address does not exist.");
        return DtoMapper.ToDto(address);
    }

    /// <summary>
    /// The procedure throws 51004 both when the address does not exist and when it belongs to another user.
    /// Both cases answer 404, so the existence of other people's addresses is not revealed.
    /// </summary>
    private static async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (SqlException ex) when (ex.Number == SqlErrorCodes.AddressNotFound)
        {
            throw new ItemNotFoundException("The address does not exist.");
        }
    }
}
