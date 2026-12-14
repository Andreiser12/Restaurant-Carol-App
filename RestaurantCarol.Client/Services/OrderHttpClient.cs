using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.Client.Services;

public class OrderHttpClient : ApiClientBase, IOrderHttpClient
{
    public OrderHttpClient(HttpClient http, AuthenticationStateProvider auth) : base(http, auth) { }

    public Task<ApiResult<OrderQuoteDto>> GetQuoteAsync(List<OrderItemRequest> items, bool redeemPoints = false) =>
        PostAsync<OrderQuoteDto>(redeemPoints ? "api/orders/quote?redeemPoints=true" : "api/orders/quote", items);

    public Task<ApiResult<LoyaltyInfoDto>> GetMyPointsAsync() =>
        GetAsync<LoyaltyInfoDto>("api/orders/points");

    public Task<ApiResult<OrderDto>> PlaceOrderAsync(PlaceOrderRequest request) =>
        PostAsync<OrderDto>("api/orders", request);

    public Task<ApiResult<List<OrderDto>>> GetMyOrdersAsync() =>
        GetAsync<List<OrderDto>>("api/orders/mine");

    public Task<ApiResult<OrderDto>> CancelMyOrderAsync(int orderId) =>
        PostAsync<OrderDto>($"api/orders/{orderId}/cancel");

    public Task<ApiResult<CheckoutSessionDto>> StartOnlinePaymentAsync(PlaceOrderRequest request) =>
        PostAsync<CheckoutSessionDto>("api/payments/checkout-session", request);

    public Task<ApiResult<OrderDto>> ConfirmOnlinePaymentAsync(string sessionId) =>
        PostAsync<OrderDto>("api/payments/confirm", new ConfirmPaymentRequest { SessionId = sessionId });

    public Task<ApiResult<List<OrderDto>>> GetAllOrdersAsync(bool activeOnly) =>
        GetAsync<List<OrderDto>>($"api/orders?activeOnly={(activeOnly ? "true" : "false")}");

    public Task<ApiResult<OrderDto>> ChangeStatusAsync(int orderId, OrderStatus status) =>
        PutAsync<OrderDto>($"api/orders/{orderId}/status", new UpdateOrderStatusRequest { Status = status });

    public Task<ApiResult<List<OrderDto>>> GetDeliveryOrdersAsync() =>
        GetAsync<List<OrderDto>>("api/orders/delivery");

    public Task<ApiResult<OrderDto>> ConfirmDeliveryAsync(int orderId) =>
        PostAsync<OrderDto>($"api/orders/{orderId}/deliver");
}
