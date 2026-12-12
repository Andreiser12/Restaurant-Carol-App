namespace RestaurantCarol.API.Services;

/// <summary>
/// Regulile comerciale, citite din appsettings.json (sectiunea "Orders").
/// Valorile implicite sunt aceleasi ca in App.config din aplicatia WPF.
/// </summary>
public class OrderSettings
{
    public const string SectionName = "Orders";

    /// <summary>Procentul de discount (pentru client fidel sau comanda mare).</summary>
    public decimal DiscountPercent { get; set; } = 5;

    /// <summary>De la ce valoare a mancarii se acorda discount.</summary>
    public decimal LargeOrderThreshold { get; set; } = 200;

    /// <summary>Client fidel = cel putin atatea comenzi LIVRATE in ultimele LoyalCustomerIntervalDays zile.</summary>
    public int LoyalCustomerOrderCount { get; set; } = 3;

    /// <summary>Intervalul, in zile, pentru regula de client fidel.</summary>
    public int LoyalCustomerIntervalDays { get; set; } = 30;

    /// <summary>Peste aceasta suma (dupa discount) transportul este gratuit.</summary>
    public decimal FreeDeliveryThreshold { get; set; } = 100;

    public decimal DeliveryCost { get; set; } = 15;

    public int EstimatedDeliveryMinutes { get; set; } = 60;

    public int LowStockThreshold { get; set; } = 500;
}
