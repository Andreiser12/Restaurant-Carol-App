using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Infrastructure.Logging;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Services;

public class OrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IMenuRepository _menuRepository;
    private readonly OrderPricingCalculator _pricing;
    private readonly OrderSettings _settings;
    private readonly IAddressRepository _addressRepository;
    private readonly IPaymentGateway _payments;
    private readonly ILogger _activityLog;

    /// <summary>The currency of online payments (the ISO code, in lower case, as Stripe requires).</summary>
    private const string Currency = "ron";

    public OrderService(IOrderRepository orderRepository, IMenuRepository menuRepository,
                        OrderPricingCalculator pricing, OrderSettings settings,
                        IAddressRepository addressRepository, IPaymentGateway payments,
                        ILoggerFactory loggerFactory)
    {
        _orderRepository = orderRepository;
        _menuRepository = menuRepository;
        _pricing = pricing;
        _settings = settings;
        _addressRepository = addressRepository;
        _payments = payments;
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    // ------------------------------------------------------------------ client

    /// <summary>Computes the costs without placing the order (for the checkout page).</summary>
    public async Task<OrderQuoteDto> QuoteAsync(int userId, IEnumerable<OrderItemRequest> items)
    {
        var lines = await BuildLinesAsync(items);
        return await CalculateAsync(userId, lines);
    }

    /// <summary>Order paid in cash, on delivery.</summary>
    public async Task<OrderDto> PlaceOrderAsync(int userId, PlaceOrderRequest request)
    {
        var lines = await BuildLinesAsync(request.Items);
        var quote = await CalculateAsync(userId, lines);
        var orderId = await SaveOrderAsync(userId, request.AddressId, lines, quote, paymentId: null);
        return await GetForCustomerAsync(userId, orderId);
    }

    // ------------------------------------------------------------------ online payment (Stripe)

    /// <summary>
    /// Step 1: checks the cart and the address, computes the total on the server and creates the payment page.
    /// The order is NOT saved yet: it is saved only after the payment is confirmed (step 2).
    /// The items and the address are kept on the payment session (metadata).
    /// </summary>
    public async Task<string> StartOnlinePaymentAsync(int userId, string customerEmail, PlaceOrderRequest request, string clientBaseUrl)
    {
        EnsurePaymentsConfigured();

        var lines = await BuildLinesAsync(request.Items);
        var addresses = await _addressRepository.GetForUserAsync(userId);
        if (!addresses.Any(a => a.Id == request.AddressId))
            throw new ValidationBadRequestException("The selected delivery address does not exist.");

        // The stock is checked before paying, so money is not taken for an impossible order.
        var outOfStock = lines.FirstOrDefault(l => l.Dish.PortionSize * l.Quantity > l.Dish.TotalStock);
        if (outOfStock is not null)
            throw new ValidationBadRequestException($"Insufficient stock for '{outOfStock.Dish.Name}'.");

        var quote = await CalculateAsync(userId, lines);
        var baseUrl = clientBaseUrl.TrimEnd('/');

        var session = await _payments.CreateCheckoutSessionAsync(new PaymentRequest(
            Amount: quote.Total,
            Currency: Currency,
            Description: $"Restaurant Carol order ({lines.Sum(l => l.Quantity)} items)",
            CustomerEmail: customerEmail,
            // {CHECKOUT_SESSION_ID} is replaced by Stripe with the real session id.
            SuccessUrl: $"{baseUrl}/checkout/success?session_id={{CHECKOUT_SESSION_ID}}",
            CancelUrl: $"{baseUrl}/checkout?payment=canceled",
            Metadata: new Dictionary<string, string>
            {
                ["userId"] = userId.ToString(),
                ["addressId"] = request.AddressId.ToString(),
                ["items"] = string.Join(",", lines.Select(l => $"{l.Dish.Id}x{l.Quantity}"))
            }));

        _activityLog.LogInformation("Online payment started: {Email}, {Total} RON, session {SessionId}",
            customerEmail, quote.Total, session.Id);

        return session.Url ?? throw new InvalidOperationException("Stripe did not return the payment page address.");
    }

    /// <summary>
    /// Step 2: the customer came back from the Stripe page. The payment is checked DIRECTLY with Stripe
    /// (the address in the browser can be written by anyone) and only then is the order saved.
    /// The call is idempotent: confirming the same payment again returns the same order.
    /// </summary>
    public async Task<OrderDto> ConfirmOnlinePaymentAsync(int userId, string sessionId)
    {
        EnsurePaymentsConfigured();

        if (await _orderRepository.GetOrderIdByPaymentAsync(sessionId) is int existingId)
            return await GetForCustomerAsync(userId, existingId);

        var session = await _payments.GetSessionAsync(sessionId);
        if (session is null || session.Metadata.GetValueOrDefault("userId") != userId.ToString())
            throw new ItemNotFoundException("The payment was not found.");

        if (!session.IsPaid)
            throw new ValidationBadRequestException("The payment was not completed.");

        try
        {
            var request = ParsePaymentMetadata(session.Metadata);
            var lines = await BuildLinesAsync(request.Items);
            var quote = await CalculateAsync(userId, lines);

            if (quote.Total != session.AmountTotal)
                throw new ValidationBadRequestException("The prices changed during the payment.");

            var orderId = await SaveOrderAsync(userId, request.AddressId, lines, quote, sessionId);
            _activityLog.LogInformation("Online payment confirmed: user {UserId}, {Total} RON, order {OrderId}",
                userId, session.AmountTotal, orderId);
            return await GetForCustomerAsync(userId, orderId);
        }
        catch (SqlException ex) when (ex.Number is SqlErrorCodes.UniqueIndexViolation or SqlErrorCodes.UniqueConstraintViolation)
        {
            // Two simultaneous confirmations: the second one hit the unique index on StripePaymentId.
            var orderId = await _orderRepository.GetOrderIdByPaymentAsync(sessionId)
                ?? throw new InvalidOperationException("Conflict while saving the paid order.", ex);
            return await GetForCustomerAsync(userId, orderId);
        }
        catch (BadRequestException ex)
        {
            // The money was taken, but the order cannot be created (out of stock, price changed...):
            // the payment is refunded automatically, so the customer does not pay for nothing.
            await _payments.RefundAsync(sessionId);
            _activityLog.LogWarning("Online payment refunded: user {UserId}, session {SessionId}, reason: {Reason}",
                userId, sessionId, ex.Message);
            throw new ValidationBadRequestException($"{ex.Message} The payment was fully refunded to the card.");
        }
    }

    private void EnsurePaymentsConfigured()
    {
        if (!_payments.IsConfigured)
            throw new ValidationBadRequestException("Online payment is not available at the moment. Choose cash on delivery.");
    }

    private static PlaceOrderRequest ParsePaymentMetadata(IReadOnlyDictionary<string, string> metadata)
    {
        if (!int.TryParse(metadata.GetValueOrDefault("addressId"), out var addressId))
            throw new ValidationBadRequestException("The payment data is incomplete.");

        var items = new List<OrderItemRequest>();
        foreach (var part in (metadata.GetValueOrDefault("items") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('x');
            if (pieces.Length != 2 || !int.TryParse(pieces[0], out var dishId) || !int.TryParse(pieces[1], out var quantity))
                throw new ValidationBadRequestException("The payment data is incomplete.");
            items.Add(new OrderItemRequest { DishId = dishId, Quantity = quantity });
        }
        return new PlaceOrderRequest { AddressId = addressId, Items = items };
    }

    /// <summary>Saves the order (and reserves the stock) in a single transaction, in the stored procedure.</summary>
    private async Task<int> SaveOrderAsync(int userId, int addressId, List<OrderLine> lines, OrderQuoteDto quote, string? paymentId)
    {
        var order = new Order
        {
            UserId = userId,
            AddressId = addressId,
            PaymentId = paymentId,
            Code = GenerateOrderCode(),
            EstimatedDelivery = DateTime.Now.AddMinutes(_settings.EstimatedDeliveryMinutes),
            FoodCost = quote.FoodCost,
            DeliveryCost = quote.DeliveryCost,
            Discount = quote.Discount,
            Items = lines.Select(l => new OrderItem { DishId = l.Dish.Id, Quantity = l.Quantity }).ToList()
        };

        try
        {
            order.Id = await _orderRepository.PlaceOrderAsync(order);
        }
        catch (SqlException ex) when (ex.Number is SqlErrorCodes.InsufficientStock or SqlErrorCodes.EmptyOrder)
        {
            throw new ValidationBadRequestException(ex.Message);
        }
        catch (SqlException ex) when (ex.Number == SqlErrorCodes.AddressNotOwned)
        {
            throw new ValidationBadRequestException("The selected delivery address does not exist.");
        }

        _activityLog.LogInformation("Order placed: {Code}, user {UserId}, {Total} RON, payment {Payment}",
            order.Code, userId, quote.Total, paymentId is null ? "on delivery" : "online");
        return order.Id;
    }

    public async Task<List<OrderDto>> GetCustomerOrdersAsync(int userId) =>
        (await _orderRepository.GetForCustomerAsync(userId)).Select(DtoMapper.ToDto).ToList();

    public async Task<OrderDto> GetForCustomerAsync(int userId, int orderId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        // Another customer's order => 404 (not 403), so its existence is not confirmed.
        if (order == null || order.UserId != userId)
            throw new ItemNotFoundException("The order does not exist.");
        return DtoMapper.ToDto(order);
    }

    /// <summary>The customer can cancel the order only until it leaves for them.</summary>
    public async Task<OrderDto> CancelByCustomerAsync(int userId, int orderId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        if (order == null || order.UserId != userId)
            throw new ItemNotFoundException("The order does not exist.");

        if (order.Status is not (OrderStatus.Registered or OrderStatus.Preparing))
            throw new ValidationBadRequestException("The order can no longer be cancelled: it has already left or is finished.");

        await _orderRepository.UpdateStatusAsync(orderId, OrderStatus.Cancelled);
        await RefundIfPaidOnlineAsync(order);
        return await GetForCustomerAsync(userId, orderId);
    }

    /// <summary>An order paid by card and then cancelled gets its money back.</summary>
    private async Task RefundIfPaidOnlineAsync(Order order)
    {
        if (order.PaymentId is null || !_payments.IsConfigured) return;

        await _payments.RefundAsync(order.PaymentId);
        _activityLog.LogInformation("Payment refunded for cancelled order {Code} ({Total} RON)", order.Code, order.Total);
    }

    // ------------------------------------------------------------------ staff

    public async Task<List<OrderDto>> GetAllAsync(bool activeOnly) =>
        (await _orderRepository.GetAllAsync(activeOnly)).Select(DtoMapper.ToDto).ToList();

    public async Task<List<OrderDto>> GetOutForDeliveryAsync() =>
        (await _orderRepository.GetOutForDeliveryAsync()).Select(DtoMapper.ToDto).ToList();

    /// <summary>
    /// The order flow in the kitchen:
    ///   Registered -> Preparing -> Out for delivery  (chef or manager)
    ///   any non-final state -> Cancelled              (manager only)
    /// Delivery (-> Delivered) is confirmed separately, by the delivery driver.
    /// </summary>
    public async Task<OrderDto> ChangeStatusByStaffAsync(int orderId, OrderStatus newStatus, bool isManager)
    {
        var order = await _orderRepository.GetByIdAsync(orderId)
            ?? throw new ItemNotFoundException("The order does not exist.");

        bool allowed = (order.Status, newStatus) switch
        {
            (OrderStatus.Registered, OrderStatus.Preparing) => true,
            (OrderStatus.Preparing, OrderStatus.OutForDelivery) => true,
            (_, OrderStatus.Cancelled) => isManager && !order.IsFinal,
            _ => false
        };

        if (!allowed)
            throw new ValidationBadRequestException("This status change is not allowed.");

        await _orderRepository.UpdateStatusAsync(orderId, newStatus);
        if (newStatus == OrderStatus.Cancelled)
            await RefundIfPaidOnlineAsync(order);
        return DtoMapper.ToDto((await _orderRepository.GetByIdAsync(orderId))!);
    }

    /// <summary>The delivery driver confirms the delivery. The stock was already reserved when the order was placed.</summary>
    public async Task<OrderDto> ConfirmDeliveryAsync(int orderId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId)
            ?? throw new ItemNotFoundException("The order does not exist.");

        if (order.Status != OrderStatus.OutForDelivery)
            throw new ValidationBadRequestException("Only orders that are out for delivery can be marked as delivered.");

        await _orderRepository.UpdateStatusAsync(orderId, OrderStatus.Delivered);
        return DtoMapper.ToDto((await _orderRepository.GetByIdAsync(orderId))!);
    }

    // ------------------------------------------------------------------ calculations

    private sealed record OrderLine(Dish Dish, int Quantity);

    /// <summary>
    /// Turns the requested items into order lines with the prices from the database.
    /// The same dish sent twice is merged into a single line.
    /// </summary>
    private async Task<List<OrderLine>> BuildLinesAsync(IEnumerable<OrderItemRequest> items)
    {
        var quantities = new Dictionary<int, int>();
        foreach (var item in items)
        {
            if (item.Quantity <= 0)
                throw new ValidationBadRequestException("The quantity must be positive.");
            quantities[item.DishId] = quantities.GetValueOrDefault(item.DishId) + item.Quantity;
        }

        if (quantities.Count == 0)
            throw new ValidationBadRequestException("The cart is empty.");

        // A single query for the whole menu, then a Dictionary lookup (O(1) per item).
        var menu = (await _menuRepository.GetDishesAsync()).ToDictionary(d => d.Id);

        var lines = new List<OrderLine>();
        foreach (var (dishId, quantity) in quantities)
        {
            if (!menu.TryGetValue(dishId, out var dish))
                throw new ValidationBadRequestException($"The dish with id {dishId} is no longer on the menu.");
            if (quantity > 50)
                throw new ValidationBadRequestException($"You can order at most 50 portions of '{dish.Name}'.");
            lines.Add(new OrderLine(dish, quantity));
        }
        return lines;
    }

    private async Task<OrderQuoteDto> CalculateAsync(int userId, List<OrderLine> lines)
    {
        decimal foodCost = lines.Sum(l => l.Dish.Price * l.Quantity);
        int recentOrders = await _orderRepository.CountRecentOrdersAsync(userId, _settings.LoyalCustomerIntervalDays);
        bool isLoyal = recentOrders >= _settings.LoyalCustomerOrderCount;
        return _pricing.Calculate(foodCost, isLoyal);
    }

    /// <summary>
    /// A unique code that is hard to guess: RC-yyMMdd-XXXXXX (6 random hexadecimal characters,
    /// generated cryptographically). The column has a UNIQUE constraint, so a collision
    /// (a chance of 1 in ~16 million per day) would be rejected by the database.
    /// </summary>
    private static string GenerateOrderCode() =>
        $"RC-{DateTime.Now:yyMMdd}-{RandomNumberGenerator.GetHexString(6)}";
}
