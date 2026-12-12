using RestaurantCarol.Application.Mapping;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Domain.Exceptions;

namespace RestaurantCarol.Application.Contexts;

/// <summary>Application layer: the customer's delivery addresses (at most 10, ownership checked by the database).</summary>
public class AddressContext
{
    private const int MaxAddressesPerUser = 10;
    private readonly IAddressRepository _addressRepository;

    public AddressContext(IAddressRepository addressRepository)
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
        await _addressRepository.UpdateAsync(addressId, userId, request.Text.Trim());
        if (request.IsDefault)
            await _addressRepository.SetDefaultAsync(addressId, userId);
        return await GetOwnedAsync(userId, addressId);
    }

    // A missing address, or one of another user, makes the repository throw ItemNotFoundException (404).
    public Task SetDefaultAsync(int userId, int addressId) =>
        _addressRepository.SetDefaultAsync(addressId, userId);

    public Task DeleteAsync(int userId, int addressId) =>
        _addressRepository.DeleteAsync(addressId, userId);

    private async Task<AddressDto> GetOwnedAsync(int userId, int addressId)
    {
        var address = (await _addressRepository.GetForUserAsync(userId)).FirstOrDefault(a => a.Id == addressId)
            ?? throw new ItemNotFoundException("The address does not exist.");
        return DtoMapper.ToDto(address);
    }
}
