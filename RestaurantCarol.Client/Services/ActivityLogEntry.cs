using System.Globalization;
using System.Text.RegularExpressions;

namespace RestaurantCarol.Client.Services;

/// <summary>How an entry of the activity log ended, shown as a coloured chip.</summary>
public enum ActivityOutcome
{
    Done,
    Refused,
    Error
}

/// <summary>
/// One line of the activity log, turned into something a person can read:
/// "2026-12-14 10:15:02 [INF] a@g.com (Customer) | POST /api/orders | 201 | 35 ms | IP ::1"
/// becomes: 10:15 · a@g.com · Customer · "Placed an order" · Done.
/// The lines written by the server about one event (login, payment, CSRF...) keep their own text as the action.
/// </summary>
public sealed partial class ActivityLogEntry
{
    public DateTime? Time { get; init; }

    /// <summary>The email, "Guest" or "System" (for messages that are not tied to a user).</summary>
    public string Who { get; init; } = "System";

    /// <summary>The role as written in the token (Customer, Manager...), or null.</summary>
    public string? Role { get; init; }

    public string Action { get; init; } = string.Empty;

    /// <summary>
    /// Why the server refused the request, in plain words (e.g. "Not allowed for this role"); null when it was done.
    /// The manager does not need to know HTTP methods, addresses or status codes, so those are not shown.
    /// </summary>
    public string? Reason { get; init; }

    public ActivityOutcome Outcome { get; init; }

    /// <summary>
    /// A request that only reads data (opening a page, loading the menu...). There are many of them
    /// and they say little, so the page hides them unless the manager asks for them.
    /// </summary>
    public bool IsPageView { get; init; }

    /// <summary>The original line, kept for the tooltip.</summary>
    public string Raw { get; init; } = string.Empty;

    [GeneratedRegex(@"^(?<time>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}) \[(?<level>[A-Z]{3})\] (?<message>.*)$")]
    private static partial Regex LineRegex();

    // "a@g.com (Customer) | GET /api/menu/dishes?x=1 | 200 | 20 ms | IP ::1"  or  "guest | ..."
    [GeneratedRegex(@"^(?<user>.+?) \| (?<method>[A-Z]+) (?<path>\S+) \| (?<status>\d{3}) \| ")]
    private static partial Regex RequestRegex();

    [GeneratedRegex(@"^(?<email>\S+) \((?<role>[^)]*)\)$")]
    private static partial Regex UserRegex();

    [GeneratedRegex(@"^Successful login: (?<email>\S+) \(""?(?<role>[^)""]*)""?\)$")]
    private static partial Regex LoginRegex();

    [GeneratedRegex(@"^Failed login for (?<email>\S+)$")]
    private static partial Regex FailedLoginRegex();

    public static ActivityLogEntry Parse(string line)
    {
        var match = LineRegex().Match(line);
        if (!match.Success)
            return new ActivityLogEntry { Action = line, Raw = line };

        var time = DateTime.TryParseExact(match.Groups["time"].Value, "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : (DateTime?)null;
        var level = match.Groups["level"].Value;
        var message = match.Groups["message"].Value;

        var request = RequestRegex().Match(message);
        if (request.Success)
            return FromRequest(request, time, line);

        // A message written by the server about one event.
        var levelOutcome = level switch
        {
            "ERR" or "FTL" => ActivityOutcome.Error,
            "WRN" => ActivityOutcome.Refused,
            _ => ActivityOutcome.Done
        };

        var login = LoginRegex().Match(message);
        if (login.Success)
            return new ActivityLogEntry
            {
                Time = time, Who = login.Groups["email"].Value, Role = login.Groups["role"].Value,
                Action = "Logged in", Outcome = ActivityOutcome.Done, Raw = line
            };

        var failedLogin = FailedLoginRegex().Match(message);
        if (failedLogin.Success)
            return new ActivityLogEntry
            {
                Time = time, Who = failedLogin.Groups["email"].Value,
                Action = "Tried to log in with a wrong password", Outcome = ActivityOutcome.Refused, Raw = line
            };

        return new ActivityLogEntry { Time = time, Action = message, Outcome = levelOutcome, Raw = line };
    }

    private static ActivityLogEntry FromRequest(Match request, DateTime? time, string line)
    {
        var userText = request.Groups["user"].Value;
        string who = "Guest";
        string? role = null;
        var user = UserRegex().Match(userText);
        if (user.Success)
        {
            who = user.Groups["email"].Value;
            role = user.Groups["role"].Value;
        }

        var method = request.Groups["method"].Value;
        var fullPath = request.Groups["path"].Value;
        var path = fullPath.Split('?')[0].TrimEnd('/').ToLowerInvariant();
        var status = int.Parse(request.Groups["status"].Value, CultureInfo.InvariantCulture);

        var (action, isPageView) = Describe(method, path);
        var outcome = status >= 500 ? ActivityOutcome.Error
                    : status >= 400 ? ActivityOutcome.Refused
                    : ActivityOutcome.Done;

        return new ActivityLogEntry
        {
            Time = time, Who = who, Role = role, Action = action, Reason = ReasonFor(status),
            Outcome = outcome, IsPageView = isPageView, Raw = line
        };
    }

    /// <summary>The HTTP status of a refused or failed request, in words.</summary>
    private static string? ReasonFor(int status) => status switch
    {
        < 400 => null,
        400 or 422 => "The data sent was not valid",
        401 => "Not logged in",
        403 => "Not allowed for this role",
        404 => "Not found",
        405 => "This action does not exist",
        409 => "Conflicts with the existing data",
        413 => "The file is too large",
        415 => "This file type is not accepted",
        429 => "Too many requests, blocked for a while",
        >= 500 => "Server error",
        _ => "Refused by the server"
    };

    /// <summary>The request in words (the routes of the API controllers), and whether it only reads data.</summary>
    private static (string Action, bool IsPageView) Describe(string method, string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries); // ["api", "orders", "12", "cancel"]
        var id = segments.FirstOrDefault(s => s.All(char.IsDigit));
        var shape = string.Join('/', segments.Select(s => s.All(char.IsDigit) ? "{id}" : s));

        return (method, shape) switch
        {
            ("POST", "api/auth/login") => ("Login attempt", true),          // the server also writes the result, with the email
            ("POST", "api/auth/register") => ("Created a customer account", false),
            ("GET", "api/auth/me") => ("Opened the site", true),
            ("GET", "api/auth/captcha") => ("Opened the login form", true),

            ("GET", "api/menu/categories" or "api/menu/dishes" or "api/menu/dishes/popular" or "api/menu/allergens")
                => ("Viewed the menu", true),
            ("GET", "api/menu/dishes/{id}") => ($"Viewed dish #{id}", true),
            ("GET", "api/menu/dishes/low-stock") => ("Checked the low stock", true),
            ("POST", "api/menu/categories") => ("Added a menu category", false),
            ("POST", "api/menu/dishes") => ("Added a dish", false),
            ("PUT", "api/menu/dishes/{id}") => ($"Edited dish #{id}", false),
            ("DELETE", "api/menu/dishes/{id}") => ($"Deleted dish #{id}", false),
            ("POST", "api/menu/dishes/image") => ("Uploaded a dish picture", false),

            ("GET", "api/addresses") => ("Viewed their addresses", true),
            ("POST", "api/addresses") => ("Added an address", false),
            ("PUT", "api/addresses/{id}") => ("Edited an address", false),
            ("PUT", "api/addresses/{id}/default") => ("Changed the default address", false),
            ("DELETE", "api/addresses/{id}") => ("Deleted an address", false),

            ("POST", "api/orders/quote") => ("Checked the order total", true),
            ("POST", "api/orders") => ("Placed an order", false),
            ("GET", "api/orders/mine") => ("Viewed their orders", true),
            ("POST", "api/orders/{id}/cancel") => ($"Cancelled order #{id}", false),
            ("GET", "api/orders") => ("Viewed the orders", true),
            ("PUT", "api/orders/{id}/status") => ($"Moved order #{id} to the next step", false),
            ("GET", "api/orders/delivery") => ("Viewed the deliveries", true),
            ("POST", "api/orders/{id}/deliver") => ($"Delivered order #{id}", false),

            ("POST", "api/payments/checkout-session") => ("Started an online payment", false),
            ("POST", "api/payments/confirm") => ("Confirmed an online payment", false),

            ("GET", "api/logs" or "api/logs/days") => ("Viewed the activity log", true),

            ("GET", _) => ("Opened an unknown page", true),
            _ => ("Unknown request", false)
        };
    }
}
