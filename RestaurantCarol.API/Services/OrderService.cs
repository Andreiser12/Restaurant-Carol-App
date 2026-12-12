using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Services;

public class OrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IMenuRepository _menuRepository;
    private readonly OrderPricingCalculator _pricing;
    private readonly OrderSettings _settings;

    public OrderService(IOrderRepository orderRepository, IMenuRepository menuRepository,
                        OrderPricingCalculator pricing, OrderSettings settings)
    {
        _orderRepository = orderRepository;
        _menuRepository = menuRepository;
        _pricing = pricing;
        _settings = settings;
    }

    // ------------------------------------------------------------------ client

    /// <summary>Calculeaza costurile fara sa plaseze comanda (pentru pagina de checkout).</summary>
    public async Task<OrderQuoteDto> QuoteAsync(int userId, IEnumerable<OrderItemRequest> items)
    {
        var lines = await BuildLinesAsync(items);
        return await CalculateAsync(userId, lines);
    }

    public async Task<OrderDto> PlaceOrderAsync(int userId, PlaceOrderRequest request)
    {
        var lines = await BuildLinesAsync(request.Items);
        var quote = await CalculateAsync(userId, lines);

        var order = new Order
        {
            UserId = userId,
            AddressId = request.AddressId,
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

        return await GetForCustomerAsync(userId, order.Id);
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
        return await GetForCustomerAsync(userId, orderId);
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
