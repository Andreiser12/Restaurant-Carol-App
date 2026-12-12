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
        OrderStatus.Registered => "Registered",
        OrderStatus.Preparing => "Preparing",
        OrderStatus.OutForDelivery => "Out for delivery",
        OrderStatus.Delivered => "Delivered",
        OrderStatus.Cancelled => "Cancelled",
        _ => status.ToString()
    };
}
