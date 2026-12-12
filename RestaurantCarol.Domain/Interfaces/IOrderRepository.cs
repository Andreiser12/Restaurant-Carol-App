using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Domain.Interfaces;

public interface IOrderRepository
{
    Task<int> PlaceOrderAsync(Order order);
    Task<Order?> GetByIdAsync(int orderId);
    /// <summary>Comanda creata pentru plata online cu acest id, sau null daca nu exista inca.</summary>
    Task<int?> GetOrderIdByPaymentAsync(string paymentId);
    Task<List<Order>> GetForCustomerAsync(int userId);
    Task<List<Order>> GetAllAsync(bool activeOnly);
    Task<List<Order>> GetOutForDeliveryAsync();
    Task UpdateStatusAsync(int orderId, OrderStatus status);
    /// <summary>Numarul comenzilor livrate ale clientului in ultimele <paramref name="days"/> zile.</summary>
    Task<int> CountRecentOrdersAsync(int userId, int days);
}
