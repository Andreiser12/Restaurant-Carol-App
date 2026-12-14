namespace RestaurantCarol.Shared.Enums;

public enum UserRole
{
    Customer,
    Chef,
    DeliveryDriver,
    Manager
}

public static class UserRoleText
{
    public static string ToDisplayText(this UserRole role) => role switch
    {
        UserRole.Customer => "Customer",
        UserRole.Chef => "Chef",
        UserRole.DeliveryDriver => "Delivery driver",
        UserRole.Manager => "Manager",
        _ => role.ToString()
    };
}
