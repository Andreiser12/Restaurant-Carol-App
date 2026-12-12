namespace RestaurantCarol.Domain.Enums;

/// <summary>
/// Starile prin care trece o comanda. Ordinea fireasca:
/// Registered -> Preparing -> OutForDelivery -> Delivered.
/// Cancelled este o stare finala la care se poate ajunge inainte de livrare.
/// </summary>
public enum OrderStatus
{
    Registered,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled
}
