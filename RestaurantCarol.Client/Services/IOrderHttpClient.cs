using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.Client.Services;

public interface IOrderHttpClient
{
    // customer
    Task<ApiResult<OrderQuoteDto>> GetQuoteAsync(List<OrderItemRequest> items, bool redeemPoints = false);
    Task<ApiResult<LoyaltyInfoDto>> GetMyPointsAsync();
    Task<ApiResult<OrderDto>> PlaceOrderAsync(PlaceOrderRequest request);
    Task<ApiResult<List<OrderDto>>> GetMyOrdersAsync();
    Task<ApiResult<OrderDto>> CancelMyOrderAsync(int orderId);

    // online payment (Stripe)
    Task<ApiResult<CheckoutSessionDto>> StartOnlinePaymentAsync(PlaceOrderRequest request);
    Task<ApiResult<OrderDto>> ConfirmOnlinePaymentAsync(string sessionId);

    // chef / manager
    Task<ApiResult<List<OrderDto>>> GetAllOrdersAsync(bool activeOnly);
    Task<ApiResult<OrderDto>> ChangeStatusAsync(int orderId, OrderStatus status);

    // delivery driver / manager
    Task<ApiResult<List<OrderDto>>> GetDeliveryOrdersAsync();
    Task<ApiResult<OrderDto>> ConfirmDeliveryAsync(int orderId);
}
