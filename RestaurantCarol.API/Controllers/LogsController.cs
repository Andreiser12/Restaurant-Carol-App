using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.Infrastructure.Logging;
using RestaurantCarol.Shared.DTOs.Logs;

namespace RestaurantCarol.API.Controllers;

/// <summary>
/// Consultarea jurnalului de activitate (fisierele logs/activitate-AAAAMMZZ.log). Doar managerul are acces.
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

    /// <summary>Zilele pentru care exista jurnal, cea mai recenta prima.</summary>
    [HttpGet("days")]
    public ActionResult<List<DateOnly>> GetDays()
    {
        if (!Directory.Exists(_folder))
            return Ok(new List<DateOnly>());

        var days = Directory.EnumerateFiles(_folder, ActivityLog.FilePrefix + "*.log")
            .Select(path => Path.GetFileNameWithoutExtension(path)[ActivityLog.FilePrefix.Length..])
            .Select(text => DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day : (DateOnly?)null)
            .Where(day => day.HasValue)
            .Select(day => day!.Value)
            .OrderByDescending(day => day)
            .ToList();
        return Ok(days);
    }

    /// <summary>Ultimele randuri din jurnalul unei zile (cele mai noi primele), optional filtrate dupa un text.</summary>
    [HttpGet]
    public async Task<ActionResult<ActivityLogDto>> Get([FromQuery] DateOnly? day = null, [FromQuery] string? search = null,
        [FromQuery] int lines = 300)
    {
        var selectedDay = day ?? DateOnly.FromDateTime(DateTime.Now);
        lines = Math.Clamp(lines, 1, MaxLines);

        // Numele fisierului e construit doar din data (validata de model binding), deci nu se poate
        // cere un fisier din afara folderului de log-uri (ex: "../appsettings.json").
        var path = Path.Combine(_folder, $"{ActivityLog.FilePrefix}{selectedDay:yyyyMMdd}.log");
        var result = new ActivityLogDto { Day = selectedDay };
        if (!System.IO.File.Exists(path))
            return Ok(result);

        // FileShare.ReadWrite: fisierul e deschis in paralel de Serilog, care scrie in el.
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
        return Ok(result);
    }
}
