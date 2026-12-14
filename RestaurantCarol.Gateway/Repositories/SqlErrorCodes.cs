namespace RestaurantCarol.Gateway.Repositories;

/// <summary>
/// The SQL Server error numbers that are handled.
/// Those from 51000 up are thrown by our procedures (THROW 51000, ...).
/// </summary>
internal static class SqlErrorCodes
{
    // Standard SQL Server errors
    public const int ForeignKeyViolation = 547;     // a value that does not exist in the referenced table
    public const int UniqueIndexViolation = 2601;
    public const int UniqueConstraintViolation = 2627;

    // Custom errors (see Database/03_StoredProcedures.sql)
    public const int InsufficientStock = 51000;
    public const int EmptyOrder = 51001;
    public const int AddressNotOwned = 51003;
    public const int AddressNotFound = 51004;
    public const int NotEnoughPoints = 51005;
    public const int OrderNotFound = 51010;
    public const int DishNotFound = 52001;
    public const int DishUsedInOrders = 52002;
}
