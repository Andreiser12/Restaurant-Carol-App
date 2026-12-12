using RestaurantCarol.Domain.Enums;

namespace RestaurantCarol.Gateway.Mapping;

/// <summary>
/// Traducerea dintre enum-urile din Domain si textele salvate in baza de date.
/// Sta in Gateway (stratul de acces la date), nu in Domain: Domain nu trebuie
/// sa stie cum arata coloanele din SQL.
/// </summary>
public static class DbEnumMapper
{
    public static string ToDb(UserRole role) => role switch
    {
        UserRole.Customer => "Client",
        UserRole.Chef => "Bucatar",
        UserRole.DeliveryDriver => "Livrator",
        UserRole.Manager => "Manager",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    };

    public static UserRole ToUserRole(string? value) => value?.Trim() switch
    {
        "Client" => UserRole.Customer,
        "Bucatar" => UserRole.Chef,
        "Livrator" => UserRole.DeliveryDriver,
        "Manager" => UserRole.Manager,
        // Un rol necunoscut primeste cele mai mici drepturi.
        _ => UserRole.Customer
    };

    public static string ToDb(CategoryType type) => type switch
    {
        CategoryType.Food => "Mancare",
        CategoryType.Drinks => "Bauturi",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static CategoryType ToCategoryType(string? value) =>
        string.Equals(value?.Trim(), "Bauturi", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(value?.Trim(), "Bautura", StringComparison.OrdinalIgnoreCase)
            ? CategoryType.Drinks
            : CategoryType.Food;

    public static string ToDb(OrderStatus status) => status switch
    {
        OrderStatus.Registered => "inregistrata",
        OrderStatus.Preparing => "se pregateste",
        OrderStatus.OutForDelivery => "a plecat la client",
        OrderStatus.Delivered => "livrata",
        OrderStatus.Cancelled => "anulata",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static OrderStatus ToOrderStatus(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "inregistrata" => OrderStatus.Registered,
        "se pregateste" => OrderStatus.Preparing,
        "a plecat la client" => OrderStatus.OutForDelivery,
        "livrata" => OrderStatus.Delivered,
        "anulata" => OrderStatus.Cancelled,
        _ => throw new InvalidOperationException($"Stare de comanda necunoscuta in baza de date: '{value}'.")
    };
}
