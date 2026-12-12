namespace RestaurantCarol.Shared.DTOs.Logs;

public class ActivityLogDto
{
    public DateOnly Day { get; set; }

    /// <summary>Cate randuri se potrivesc cu filtrul (pot fi mai multe decat cele trimise).</summary>
    public int TotalMatching { get; set; }

    /// <summary>Randurile din jurnal, cele mai noi primele.</summary>
    public List<string> Lines { get; set; } = new();
}
