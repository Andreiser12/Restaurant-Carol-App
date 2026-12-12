using RestaurantCarol.Shared.DTOs.Logs;

namespace RestaurantCarol.Client.Services;

public interface ILogsHttpClient
{
    Task<ApiResult<List<DateOnly>>> GetDaysAsync();
    Task<ApiResult<ActivityLogDto>> GetAsync(DateOnly day, string? search);
}
