using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Domain.Interfaces;

public interface IOrderRepository
{
    Task<int> PlaceOrderAsync(Order order);
    Task<Order?> GetByIdAsync(int orderId);
    /// <summary>The order created for the online payment with this id, or null if it does not exist yet.</summary>
    Task<int?> GetOrderIdByPaymentAsync(string paymentId);
    Task<List<Order>> GetForCustomerAsync(int userId);
    Task<List<Order>> GetAllAsync(bool activeOnly);
    Task<List<Order>> GetOutForDeliveryAsync();
    Task UpdateStatusAsync(int orderId, OrderStatus status);
    /// <summary>The number of the customer's delivered orders in the last <paramref name="days"/> days.</summary>
    Task<int> CountRecentOrdersAsync(int userId, int days);
    /// <summary>The customer's loyalty points (earned on delivered orders, minus the ones used).</summary>
    Task<int> GetPointsAsync(int userId);
}
