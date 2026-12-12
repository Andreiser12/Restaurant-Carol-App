namespace RestaurantCarol.Shared.DTOs.Logs;

public class ActivityLogDto
{
    public DateOnly Day { get; set; }

    /// <summary>How many lines match the filter (can be more than the ones sent).</summary>
    public int TotalMatching { get; set; }

    /// <summary>The log lines, newest first.</summary>
    public List<string> Lines { get; set; } = new();
}
