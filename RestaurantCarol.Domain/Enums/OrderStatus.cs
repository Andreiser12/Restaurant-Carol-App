namespace RestaurantCarol.Domain.Enums;

/// <summary>
/// The states an order goes through. The natural order:
/// Registered -> Preparing -> OutForDelivery -> Delivered.
/// Cancelled is a final state that can be reached before delivery.
/// </summary>
public enum OrderStatus
{
    Registered,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled
}
