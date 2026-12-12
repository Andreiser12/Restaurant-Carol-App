namespace RestaurantCarol.API.Services;

/// <summary>
/// Numerele erorilor din SQL Server pe care le tratam.
/// Cele de la 51000 in sus sunt aruncate de procedurile noastre (THROW 51000, ...).
/// </summary>
public static class SqlErrorCodes
{
    // Erori standard SQL Server
    public const int ForeignKeyViolation = 547;     // valoare care nu exista in tabela referita
    public const int UniqueIndexViolation = 2601;
    public const int UniqueConstraintViolation = 2627;

    // Erori proprii (vezi Database/03_ProceduriStocate.sql)
    public const int InsufficientStock = 51000;
    public const int EmptyOrder = 51001;
    public const int AddressNotOwned = 51003;
    public const int AddressNotFound = 51004;
    public const int OrderNotFound = 51010;
    public const int DishNotFound = 52001;
    public const int DishUsedInOrders = 52002;
    public const int DishUsedInMenus = 52003;
}
