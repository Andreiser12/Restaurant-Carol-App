using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Gateway.Mapping;

/// <summary>
/// Conversion between the Domain enums and the text stored in the database.
/// It lives in Gateway (the data access layer), not in Domain: Domain must not
/// know what the SQL columns look like.
/// </summary>
public static class DbEnumMapper
{
    public static string ToDb(UserRole role) => role switch
    {
        UserRole.Customer => "Customer",
        UserRole.Chef => "Chef",
        UserRole.DeliveryDriver => "DeliveryDriver",
        UserRole.Manager => "Manager",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    };

    public static UserRole ToUserRole(string? value) => value?.Trim() switch
    {
        "Customer" => UserRole.Customer,
        "Chef" => UserRole.Chef,
        "DeliveryDriver" => UserRole.DeliveryDriver,
        "Manager" => UserRole.Manager,
        // An unknown role gets the lowest rights.
        _ => UserRole.Customer
    };

    public static string ToDb(CategoryType type) => type switch
    {
        CategoryType.Food => "Food",
        CategoryType.Drinks => "Drinks",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static CategoryType ToCategoryType(string? value) =>
        string.Equals(value?.Trim(), "Drinks", StringComparison.OrdinalIgnoreCase)
            ? CategoryType.Drinks
            : CategoryType.Food;

    public static string ToDb(OrderStatus status) => status switch
    {
        OrderStatus.Registered => "Registered",
        OrderStatus.Preparing => "Preparing",
        OrderStatus.OutForDelivery => "OutForDelivery",
        OrderStatus.Delivered => "Delivered",
        OrderStatus.Cancelled => "Cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static OrderStatus ToOrderStatus(string? value) =>
        Enum.TryParse<OrderStatus>(value?.Trim(), ignoreCase: true, out var status) && Enum.IsDefined(status)
            ? status
            : throw new InvalidOperationException($"Unknown order status in the database: '{value}'.");
}
