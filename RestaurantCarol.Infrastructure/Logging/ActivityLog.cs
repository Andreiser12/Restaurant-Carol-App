namespace RestaurantCarol.Infrastructure.Logging;

/// <summary>
/// Jurnalul de activitate al utilizatorilor.
/// Mesajele scrise cu un logger din categoria <see cref="Category"/> ajung in fisierele
/// logs/activitate-AAAAMMZZ.log (cate unul pe zi), pe care managerul le poate consulta din site.
/// </summary>
public static class ActivityLog
{
    public const string Category = "UserActivity";

    /// <summary>Folderul cu fisierele de log, relativ la folderul aplicatiei.</summary>
    public const string Folder = "logs";

    public const string FilePrefix = "activitate-";
}
