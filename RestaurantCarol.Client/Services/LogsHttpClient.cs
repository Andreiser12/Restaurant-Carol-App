using Microsoft.AspNetCore.Components.Authorization;
using RestaurantCarol.Shared.DTOs.Logs;

namespace RestaurantCarol.Client.Services;

public class LogsHttpClient : ApiClientBase, ILogsHttpClient
{
    public LogsHttpClient(HttpClient http, AuthenticationStateProvider auth) : base(http, auth) { }

    public Task<ApiResult<List<DateOnly>>> GetDaysAsync() =>
        GetAsync<List<DateOnly>>("api/logs/days");

    public Task<ApiResult<ActivityLogDto>> GetAsync(DateOnly day, string? search)
    {
        var url = $"api/logs?day={day:yyyy-MM-dd}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search.Trim())}";
        return GetAsync<ActivityLogDto>(url);
    }
}
