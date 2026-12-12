namespace RestaurantCarol.Infrastructure.Logging;

/// <summary>
/// The users' activity log.
/// Messages written with a logger of the <see cref="Category"/> category go to the files
/// logs/activity-YYYYMMDD.log (one per day), which the manager can read on the site.
/// </summary>
public static class ActivityLog
{
    public const string Category = "UserActivity";

    /// <summary>The folder with the log files, relative to the application folder.</summary>
    public const string Folder = "logs";

    public const string FilePrefix = "activity-";
}
