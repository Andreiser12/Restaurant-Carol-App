using RestaurantCarol.Domain.Entities;
using DomainEnums = RestaurantCarol.Domain.Enums;
using SharedEnums = RestaurantCarol.Shared.Enums;
using RestaurantCarol.Shared.DTOs.Auth;
using RestaurantCarol.Shared.DTOs.Menu;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Mapping;

/// <summary>
/// Conversia dintre entitatile din Domain si DTO-urile trimise clientului.
///
/// Enum-urile se convertesc explicit, valoare cu valoare. Un cast de tipul
/// (SharedEnums.UserRole)domainRole ar copia doar numarul din spate (0, 1, 2, 3):
/// daca cineva ar schimba ordinea valorilor intr-unul din enum-uri, rolurile s-ar
/// amesteca fara nicio eroare de compilare. Cu switch, compilatorul avertizeaza
/// daca lipseste un caz, iar o valoare necunoscuta arunca exceptie.
/// </summary>
public static class DtoMapper
{
    public static SharedEnums.UserRole ToDto(DomainEnums.UserRole role) => role switch
    {
        DomainEnums.UserRole.Customer => SharedEnums.UserRole.Customer,
        DomainEnums.UserRole.Chef => SharedEnums.UserRole.Chef,
        DomainEnums.UserRole.DeliveryDriver => SharedEnums.UserRole.DeliveryDriver,
        DomainEnums.UserRole.Manager => SharedEnums.UserRole.Manager,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    };

    public static SharedEnums.CategoryType ToDto(DomainEnums.CategoryType type) => type switch
    {
        DomainEnums.CategoryType.Food => SharedEnums.CategoryType.Food,
        DomainEnums.CategoryType.Drinks => SharedEnums.CategoryType.Drinks,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static DomainEnums.CategoryType ToDomain(SharedEnums.CategoryType type) => type switch
    {
        SharedEnums.CategoryType.Food => DomainEnums.CategoryType.Food,
        SharedEnums.CategoryType.Drinks => DomainEnums.CategoryType.Drinks,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static SharedEnums.OrderStatus ToDto(DomainEnums.OrderStatus status) => status switch
    {
        DomainEnums.OrderStatus.Registered => SharedEnums.OrderStatus.Registered,
        DomainEnums.OrderStatus.Preparing => SharedEnums.OrderStatus.Preparing,
        DomainEnums.OrderStatus.OutForDelivery => SharedEnums.OrderStatus.OutForDelivery,
        DomainEnums.OrderStatus.Delivered => SharedEnums.OrderStatus.Delivered,
        DomainEnums.OrderStatus.Cancelled => SharedEnums.OrderStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static DomainEnums.OrderStatus ToDomain(SharedEnums.OrderStatus status) => status switch
    {
        SharedEnums.OrderStatus.Registered => DomainEnums.OrderStatus.Registered,
        SharedEnums.OrderStatus.Preparing => DomainEnums.OrderStatus.Preparing,
        SharedEnums.OrderStatus.OutForDelivery => DomainEnums.OrderStatus.OutForDelivery,
        SharedEnums.OrderStatus.Delivered => DomainEnums.OrderStatus.Delivered,
        SharedEnums.OrderStatus.Cancelled => DomainEnums.OrderStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static UserDto ToDto(User user) => new()
    {
        Id = user.Id,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        Role = ToDto(user.Role),
        LoyaltyPoints = user.LoyaltyPoints
    };

    public static CategoryDto ToDto(Category category) => new()
    {
        Id = category.Id,
        Name = category.Name,
        Type = ToDto(category.Type),
        ImagePath = category.ImagePath
    };

    public static AllergenDto ToDto(Allergen allergen) => new()
    {
        Id = allergen.Id,
        Name = allergen.Name
    };

    public static DishDto ToDto(Dish dish) => new()
    {
        Id = dish.Id,
        Name = dish.Name,
        Price = dish.Price,
        PortionSize = dish.PortionSize,
        TotalStock = dish.TotalStock,
        Description = dish.Description,
        Calories = dish.Calories,
        Fats = dish.Fats,
        Carbohydrates = dish.Carbohydrates,
        Proteins = dish.Proteins,
        Salt = dish.Salt,
        CategoryId = dish.CategoryId,
        CategoryName = dish.CategoryName,
        ImagePath = dish.ImagePath,
        AllergenIds = dish.AllergenIds.ToList(),
        Allergens = dish.Allergens.Select(ToDto).ToList()
    };

    public static AddressDto ToDto(Address address) => new()
    {
        Id = address.Id,
        Text = address.Text,
        IsDefault = address.IsDefault
    };

    public static OrderDto ToDto(Order order) => new()
    {
        Id = order.Id,
        Code = order.Code,
        CreatedAt = order.CreatedAt,
        EstimatedDelivery = order.EstimatedDelivery,
        Status = ToDto(order.Status),
        FoodCost = order.FoodCost,
        DeliveryCost = order.DeliveryCost,
        Discount = order.Discount,
        Total = order.Total,
        PaidOnline = order.IsPaidOnline,
        LoyaltyPoints = order.LoyaltyPoints,
        CustomerName = $"{order.CustomerFirstName} {order.CustomerLastName}".Trim(),
        CustomerPhone = order.CustomerPhone,
        DeliveryAddress = order.DeliveryAddress,
        Items = order.Items.Select(i => new OrderItemDto { Name = i.Name, Quantity = i.Quantity }).ToList()
    };
}
