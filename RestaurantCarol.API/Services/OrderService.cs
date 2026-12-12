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

    /// <summary>Moneda platilor online (codul ISO, cu litere mici, cum il cere Stripe).</summary>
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

    /// <summary>Calculeaza costurile fara sa plaseze comanda (pentru pagina de checkout).</summary>
    public async Task<OrderQuoteDto> QuoteAsync(int userId, IEnumerable<OrderItemRequest> items)
    {
        var lines = await BuildLinesAsync(items);
        return await CalculateAsync(userId, lines);
    }

    /// <summary>Comanda cu plata numerar, la livrare.</summary>
    public async Task<OrderDto> PlaceOrderAsync(int userId, PlaceOrderRequest request)
    {
        var lines = await BuildLinesAsync(request.Items);
        var quote = await CalculateAsync(userId, lines);
        var orderId = await SaveOrderAsync(userId, request.AddressId, lines, quote, paymentId: null);
        return await GetForCustomerAsync(userId, orderId);
    }

    // ------------------------------------------------------------------ plata online (Stripe)

    /// <summary>
    /// Pasul 1: verifica cosul si adresa, calculeaza totalul pe server si creeaza pagina de plata.
    /// Comanda NU se salveaza inca: se salveaza abia dupa ce plata este confirmata (pasul 2).
    /// Produsele si adresa se pastreaza pe sesiunea de plata (metadata).
    /// </summary>
    public async Task<string> StartOnlinePaymentAsync(int userId, string customerEmail, PlaceOrderRequest request, string clientBaseUrl)
    {
        EnsurePaymentsConfigured();

        var lines = await BuildLinesAsync(request.Items);
        var addresses = await _addressRepository.GetForUserAsync(userId);
        if (!addresses.Any(a => a.Id == request.AddressId))
            throw new ValidationBadRequestException("Adresa de livrare aleasa nu exista.");

        // Verificam stocul inainte de plata, ca sa nu incasam bani pentru o comanda imposibila.
        var outOfStock = lines.FirstOrDefault(l => l.Dish.PortionSize * l.Quantity > l.Dish.TotalStock);
        if (outOfStock is not null)
            throw new ValidationBadRequestException($"Stoc insuficient pentru '{outOfStock.Dish.Name}'.");

        var quote = await CalculateAsync(userId, lines);
        var baseUrl = clientBaseUrl.TrimEnd('/');

        var session = await _payments.CreateCheckoutSessionAsync(new PaymentRequest(
            Amount: quote.Total,
            Currency: Currency,
            Description: $"Comanda Restaurant Carol ({lines.Sum(l => l.Quantity)} produse)",
            CustomerEmail: customerEmail,
            // {CHECKOUT_SESSION_ID} este inlocuit de Stripe cu id-ul real al sesiunii.
            SuccessUrl: $"{baseUrl}/checkout/success?session_id={{CHECKOUT_SESSION_ID}}",
            CancelUrl: $"{baseUrl}/checkout?payment=canceled",
            Metadata: new Dictionary<string, string>
            {
                ["userId"] = userId.ToString(),
                ["addressId"] = request.AddressId.ToString(),
                ["items"] = string.Join(",", lines.Select(l => $"{l.Dish.Id}x{l.Quantity}"))
            }));

        _activityLog.LogInformation("Plata online inceputa: {Email}, {Total} lei, sesiunea {SessionId}",
            customerEmail, quote.Total, session.Id);

        return session.Url ?? throw new InvalidOperationException("Stripe nu a intors adresa paginii de plata.");
    }

    /// <summary>
    /// Pasul 2: clientul s-a intors de pe pagina Stripe. Verificam plata DIRECT la Stripe
    /// (adresa din browser poate fi scrisa de oricine) si abia apoi salvam comanda.
    /// Apelul este idempotent: confirmarea repetata a aceleiasi plati intoarce aceeasi comanda.
    /// </summary>
    public async Task<OrderDto> ConfirmOnlinePaymentAsync(int userId, string sessionId)
    {
        EnsurePaymentsConfigured();

        if (await _orderRepository.GetOrderIdByPaymentAsync(sessionId) is int existingId)
            return await GetForCustomerAsync(userId, existingId);

        var session = await _payments.GetSessionAsync(sessionId);
        if (session is null || session.Metadata.GetValueOrDefault("userId") != userId.ToString())
            throw new ItemNotFoundException("Plata nu a fost gasita.");

        if (!session.IsPaid)
            throw new ValidationBadRequestException("Plata nu a fost finalizata.");

        try
        {
            var request = ParsePaymentMetadata(session.Metadata);
            var lines = await BuildLinesAsync(request.Items);
            var quote = await CalculateAsync(userId, lines);

            if (quote.Total != session.AmountTotal)
                throw new ValidationBadRequestException("Preturile s-au schimbat in timpul platii.");

            var orderId = await SaveOrderAsync(userId, request.AddressId, lines, quote, sessionId);
            _activityLog.LogInformation("Plata online confirmata: utilizatorul {UserId}, {Total} lei, comanda {OrderId}",
                userId, session.AmountTotal, orderId);
            return await GetForCustomerAsync(userId, orderId);
        }
        catch (SqlException ex) when (ex.Number is SqlErrorCodes.UniqueIndexViolation or SqlErrorCodes.UniqueConstraintViolation)
        {
            // Doua confirmari simultane: a doua s-a lovit de indexul unic pe IdPlataStripe.
            var orderId = await _orderRepository.GetOrderIdByPaymentAsync(sessionId)
                ?? throw new InvalidOperationException("Conflict la salvarea comenzii platite.", ex);
            return await GetForCustomerAsync(userId, orderId);
        }
        catch (BadRequestException ex)
        {
            // Banii au fost incasati, dar comanda nu se poate crea (stoc epuizat, pret schimbat...):
            // returnam automat plata, ca clientul sa nu plateasca pentru nimic.
            await _payments.RefundAsync(sessionId);
            _activityLog.LogWarning("Plata online returnata: utilizatorul {UserId}, sesiunea {SessionId}, motiv: {Reason}",
                userId, sessionId, ex.Message);
            throw new ValidationBadRequestException($"{ex.Message} Plata a fost returnata integral pe card.");
        }
    }

    private void EnsurePaymentsConfigured()
    {
        if (!_payments.IsConfigured)
            throw new ValidationBadRequestException("Plata online nu este disponibila momentan. Alege plata la livrare.");
    }

    private static PlaceOrderRequest ParsePaymentMetadata(IReadOnlyDictionary<string, string> metadata)
    {
        if (!int.TryParse(metadata.GetValueOrDefault("addressId"), out var addressId))
            throw new ValidationBadRequestException("Datele platii sunt incomplete.");

        var items = new List<OrderItemRequest>();
        foreach (var part in (metadata.GetValueOrDefault("items") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('x');
            if (pieces.Length != 2 || !int.TryParse(pieces[0], out var dishId) || !int.TryParse(pieces[1], out var quantity))
                throw new ValidationBadRequestException("Datele platii sunt incomplete.");
            items.Add(new OrderItemRequest { DishId = dishId, Quantity = quantity });
        }
        return new PlaceOrderRequest { AddressId = addressId, Items = items };
    }

    /// <summary>Salveaza comanda (si rezerva stocul) intr-o singura tranzactie, in procedura stocata.</summary>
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
            throw new ValidationBadRequestException("Adresa de livrare aleasa nu exista.");
        }

        _activityLog.LogInformation("Comanda plasata: {Code}, utilizatorul {UserId}, {Total} lei, plata {Payment}",
            order.Code, userId, quote.Total, paymentId is null ? "la livrare" : "online");
        return order.Id;
    }

    public async Task<List<OrderDto>> GetCustomerOrdersAsync(int userId) =>
        (await _orderRepository.GetForCustomerAsync(userId)).Select(DtoMapper.ToDto).ToList();

    public async Task<OrderDto> GetForCustomerAsync(int userId, int orderId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        // Comanda altui client => 404 (nu 403), ca sa nu confirmam ca exista.
        if (order == null || order.UserId != userId)
            throw new ItemNotFoundException("Comanda nu exista.");
        return DtoMapper.ToDto(order);
    }

    /// <summary>Clientul isi poate anula comanda doar pana pleaca spre el.</summary>
    public async Task<OrderDto> CancelByCustomerAsync(int userId, int orderId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        if (order == null || order.UserId != userId)
            throw new ItemNotFoundException("Comanda nu exista.");

        if (order.Status is not (OrderStatus.Registered or OrderStatus.Preparing))
            throw new ValidationBadRequestException("Comanda nu mai poate fi anulata: a plecat deja sau este finalizata.");

        await _orderRepository.UpdateStatusAsync(orderId, OrderStatus.Cancelled);
        await RefundIfPaidOnlineAsync(order);
        return await GetForCustomerAsync(userId, orderId);
    }

    /// <summary>O comanda platita cu cardul si apoi anulata isi primeste banii inapoi.</summary>
    private async Task RefundIfPaidOnlineAsync(Order order)
    {
        if (order.PaymentId is null || !_payments.IsConfigured) return;

        await _payments.RefundAsync(order.PaymentId);
        _activityLog.LogInformation("Plata returnata pentru comanda anulata {Code} ({Total} lei)", order.Code, order.Total);
    }

    // ------------------------------------------------------------------ angajati

    public async Task<List<OrderDto>> GetAllAsync(bool activeOnly) =>
        (await _orderRepository.GetAllAsync(activeOnly)).Select(DtoMapper.ToDto).ToList();

    public async Task<List<OrderDto>> GetOutForDeliveryAsync() =>
        (await _orderRepository.GetOutForDeliveryAsync()).Select(DtoMapper.ToDto).ToList();

    /// <summary>
    /// Fluxul comenzii in bucatarie:
    ///   Inregistrata -> Se pregateste -> A plecat la client  (bucatar sau manager)
    ///   orice stare nefinala -> Anulata                       (doar manager)
    /// Livrarea (-> Livrata) se confirma separat, de catre livrator.
    /// </summary>
    public async Task<OrderDto> ChangeStatusByStaffAsync(int orderId, OrderStatus newStatus, bool isManager)
    {
        var order = await _orderRepository.GetByIdAsync(orderId)
            ?? throw new ItemNotFoundException("Comanda nu exista.");

        bool allowed = (order.Status, newStatus) switch
        {
            (OrderStatus.Registered, OrderStatus.Preparing) => true,
            (OrderStatus.Preparing, OrderStatus.OutForDelivery) => true,
            (_, OrderStatus.Cancelled) => isManager && !order.IsFinal,
            _ => false
        };

        if (!allowed)
            throw new ValidationBadRequestException("Schimbarea de stare nu este permisa.");

        await _orderRepository.UpdateStatusAsync(orderId, newStatus);
        if (newStatus == OrderStatus.Cancelled)
            await RefundIfPaidOnlineAsync(order);
        return DtoMapper.ToDto((await _orderRepository.GetByIdAsync(orderId))!);
    }

    /// <summary>Livratorul confirma livrarea. Stocul a fost deja rezervat la plasarea comenzii.</summary>
    public async Task<OrderDto> ConfirmDeliveryAsync(int orderId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId)
            ?? throw new ItemNotFoundException("Comanda nu exista.");

        if (order.Status != OrderStatus.OutForDelivery)
            throw new ValidationBadRequestException("Doar comenzile plecate la client pot fi marcate ca livrate.");

        await _orderRepository.UpdateStatusAsync(orderId, OrderStatus.Delivered);
        return DtoMapper.ToDto((await _orderRepository.GetByIdAsync(orderId))!);
    }

    // ------------------------------------------------------------------ calcule

    private sealed record OrderLine(Dish Dish, int Quantity);

    /// <summary>
    /// Transforma produsele cerute in linii de comanda cu preturile din baza de date.
    /// Acelasi preparat trimis de doua ori se cumuleaza intr-o singura linie.
    /// </summary>
    private async Task<List<OrderLine>> BuildLinesAsync(IEnumerable<OrderItemRequest> items)
    {
        var quantities = new Dictionary<int, int>();
        foreach (var item in items)
        {
            if (item.Quantity <= 0)
                throw new ValidationBadRequestException("Cantitatea trebuie sa fie pozitiva.");
            quantities[item.DishId] = quantities.GetValueOrDefault(item.DishId) + item.Quantity;
        }

        if (quantities.Count == 0)
            throw new ValidationBadRequestException("Cosul este gol.");

        // O singura interogare pentru tot meniul, apoi cautare in Dictionary (O(1) per produs).
        var menu = (await _menuRepository.GetDishesAsync()).ToDictionary(d => d.Id);

        var lines = new List<OrderLine>();
        foreach (var (dishId, quantity) in quantities)
        {
            if (!menu.TryGetValue(dishId, out var dish))
                throw new ValidationBadRequestException($"Preparatul cu id {dishId} nu mai exista in meniu.");
            if (quantity > 50)
                throw new ValidationBadRequestException($"Poti comanda cel mult 50 de portii din '{dish.Name}'.");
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
    /// Cod unic, greu de ghicit: RC-yyMMdd-XXXXXX (6 caractere hexazecimale aleatoare,
    /// generate criptografic). Coloana are constrangere UNIQUE, deci o coliziune
    /// (sansa de 1 la ~16 milioane pe zi) ar fi respinsa de baza de date.
    /// </summary>
    private static string GenerateOrderCode() =>
        $"RC-{DateTime.Now:yyMMdd}-{RandomNumberGenerator.GetHexString(6)}";
}
