namespace RestaurantCarol.API.Authorization;

/// <summary>
/// The role names as they appear in the JWT token (the "role" claim).
/// Using constants instead of hand-written text in every [Authorize]
/// avoids typos (a typo would block access without any compile error).
/// </summary>
public static class Roles
{
    public const string Customer = "Customer";
    public const string Chef = "Chef";
    public const string DeliveryDriver = "DeliveryDriver";
    public const string Manager = "Manager";

    // In [Authorize(Roles = "A,B")] the comma means OR: one of the roles is enough.
    // Seeing the orders: the chef (kitchen) and the manager (dashboard, read only). Only the chef moves them forward.
    public const string Kitchen = Chef + "," + Manager;

    // Each staff member has access only to their own part of the site:
    // the menu (dishes, images) is managed only by the manager, the deliveries are confirmed only by the drivers.
    public const string MenuManagement = Manager;
    public const string Delivery = DeliveryDriver;
}
