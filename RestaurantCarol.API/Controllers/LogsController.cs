using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.Application.Logging;
using RestaurantCarol.Shared.DTOs.Logs;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.API.Controllers;

/// <summary>
/// Reading the activity log (the logs/activity-YYYYMMDD.log files). Only the manager has access.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = Roles.Manager)]
public class LogsController : ControllerBase
{
    private const int MaxLines = 1000;
    private readonly string _folder;

    public LogsController(IWebHostEnvironment environment)
    {
        _folder = Path.Combine(environment.ContentRootPath, ActivityLog.Folder);
    }

    /// <summary>The days that have a log, most recent first.</summary>
    [HttpGet("days")]
    public ActionResult<Envelope<List<DateOnly>>> GetDays()
    {
        if (!Directory.Exists(_folder))
            return this.OkEnvelope(new List<DateOnly>());

        var days = Directory.EnumerateFiles(_folder, ActivityLog.FilePrefix + "*.log")
            .Select(path => Path.GetFileNameWithoutExtension(path)[ActivityLog.FilePrefix.Length..])
            .Select(text => DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day : (DateOnly?)null)
            .Where(day => day.HasValue)
            .Select(day => day!.Value)
            .OrderByDescending(day => day)
            .ToList();
        return this.OkEnvelope(days);
    }

    /// <summary>The last lines of a day's log (newest first), optionally filtered by a text.</summary>
    [HttpGet]
    public async Task<ActionResult<Envelope<ActivityLogDto>>> Get([FromQuery] DateOnly? day = null, [FromQuery] string? search = null,
        [FromQuery] int lines = 300)
    {
        var selectedDay = day ?? DateOnly.FromDateTime(DateTime.Now);
        lines = Math.Clamp(lines, 1, MaxLines);

        // The file name is built only from the date (validated by model binding), so a file
        // outside the log folder cannot be requested (e.g. "../appsettings.json").
        var path = Path.Combine(_folder, $"{ActivityLog.FilePrefix}{selectedDay:yyyyMMdd}.log");
        var result = new ActivityLogDto { Day = selectedDay };
        if (!System.IO.File.Exists(path))
            return this.OkEnvelope(result);

        // FileShare.ReadWrite: the file is open in parallel by Serilog, which writes to it.
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        var all = new List<string>();
        while (await reader.ReadLineAsync() is { } line)
        {
            if (string.IsNullOrWhiteSpace(search) || line.Contains(search, StringComparison.OrdinalIgnoreCase))
                all.Add(line);
        }

        result.TotalMatching = all.Count;
        result.Lines = all.TakeLast(lines).Reverse().ToList();
        return this.OkEnvelope(result);
    }
}
