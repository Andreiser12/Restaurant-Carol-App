namespace RestaurantCarol.API.Authorization;

/// <summary>
/// Numele rolurilor asa cum apar in tokenul JWT (claim-ul "role").
/// Folosirea constantelor in loc de texte scrise de mana in fiecare [Authorize]
/// evita greselile de tastare (o greseala ar bloca accesul fara nicio eroare la compilare).
/// </summary>
public static class Roles
{
    public const string Customer = "Customer";
    public const string Chef = "Chef";
    public const string DeliveryDriver = "DeliveryDriver";
    public const string Manager = "Manager";

    // In [Authorize(Roles = "A,B")] virgula inseamna SAU: ajunge unul dintre roluri.
    public const string Kitchen = Chef + "," + Manager;
    public const string Delivery = DeliveryDriver + "," + Manager;
}
