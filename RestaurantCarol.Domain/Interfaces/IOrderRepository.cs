using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Domain.Interfaces;

public interface IOrderRepository
{
    Task<int> PlaceOrderAsync(Order order);
    Task<Order?> GetByIdAsync(int orderId);
    Task<List<Order>> GetForCustomerAsync(int userId);
    Task<List<Order>> GetAllAsync(bool activeOnly);
    Task<List<Order>> GetOutForDeliveryAsync();
    Task UpdateStatusAsync(int orderId, OrderStatus status);
    /// <summary>Numarul comenzilor livrate ale clientului in ultimele <paramref name="days"/> zile.</summary>
    Task<int> CountRecentOrdersAsync(int userId, int days);
}
