namespace RestaurantCarol.Shared.Enums;

public enum OrderStatus
{
    Registered,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled
}

public static class OrderStatusText
{
    public static string ToDisplayText(this OrderStatus status) => status switch
    {
        OrderStatus.Registered => "Inregistrata",
        OrderStatus.Preparing => "Se pregateste",
        OrderStatus.OutForDelivery => "A plecat la client",
        OrderStatus.Delivered => "Livrata",
        OrderStatus.Cancelled => "Anulata",
        _ => status.ToString()
    };
}
