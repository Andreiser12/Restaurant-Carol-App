using RestaurantCarol.Domain.Entities;

namespace RestaurantCarol.Domain.Interfaces;

public interface IAddressRepository
{
    Task<List<Address>> GetForUserAsync(int userId);
    Task<int> AddAsync(int userId, string text, bool isDefault);
    Task UpdateAsync(int addressId, int userId, string text);
    Task SetDefaultAsync(int addressId, int userId);
    Task DeleteAsync(int addressId, int userId);
}
