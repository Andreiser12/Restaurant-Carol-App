using RestaurantCarol.Client.Services;

namespace RestaurantCarol.Tests;

/// <summary>The Activity log page turns the raw lines of the log into readable rows.</summary>
public class ActivityLogEntryTests
{
    [Fact]
    public void ARequestBecomesWhoWhatAndResult()
    {
        var entry = ActivityLogEntry.Parse(
            "2026-12-14 10:15:02 [INF] a@g.com (Customer) | POST /api/orders | 201 | 35 ms | IP ::1");

        Assert.Equal(new DateTime(2026, 12, 14, 10, 15, 2), entry.Time);
        Assert.Equal("a@g.com", entry.Who);
        Assert.Equal("Customer", entry.Role);
        Assert.Equal("Placed an order", entry.Action);
        Assert.Equal(ActivityOutcome.Done, entry.Outcome);
        Assert.False(entry.IsPageView);
    }

    [Theory]
    [InlineData("GET /api/menu/dishes?search=pi", "Viewed the menu", true)]
    [InlineData("PUT /api/orders/12/status", "Moved order #12 to the next step", false)]
    [InlineData("DELETE /api/menu/dishes/7", "Deleted dish #7", false)]
    [InlineData("POST /api/orders/12/deliver", "Delivered order #12", false)]
    [InlineData("GET /api/nope", "Opened an unknown page", true)]
    public void TheRequestsAreDescribedInWords(string request, string action, bool isPageView)
    {
        var entry = ActivityLogEntry.Parse($"2026-12-14 10:15:02 [INF] guest | {request} | 200 | 5 ms | IP ::1");

        Assert.Equal("Guest", entry.Who);
        Assert.Null(entry.Role);
        Assert.Equal(action, entry.Action);
        Assert.Equal(isPageView, entry.IsPageView);
    }

    [Theory]
    [InlineData(200, ActivityOutcome.Done, null)]
    [InlineData(403, ActivityOutcome.Refused, "Not allowed for this role")]
    [InlineData(400, ActivityOutcome.Refused, "The data sent was not valid")]
    [InlineData(500, ActivityOutcome.Error, "Server error")]
    public void TheStatusCodeGivesTheResultInWords(int status, ActivityOutcome outcome, string? reason)
    {
        var entry = ActivityLogEntry.Parse(
            $"2026-12-14 10:15:02 [WRN] x@carol.ro (Chef) | DELETE /api/menu/dishes/3 | {status} | 5 ms | IP ::1");

        Assert.Equal(outcome, entry.Outcome);
        Assert.Equal(reason, entry.Reason);
    }

    [Fact]
    public void TheLoginMessagesKeepTheEmail()
    {
        var ok = ActivityLogEntry.Parse("2026-12-14 10:15:02 [INF] Successful login: a@g.com (\"Customer\")");
        Assert.Equal(("a@g.com", "Customer", "Logged in"), (ok.Who, ok.Role, ok.Action));

        var failed = ActivityLogEntry.Parse("2026-12-14 10:15:02 [WRN] Failed login for b@g.com");
        Assert.Equal("b@g.com", failed.Who);
        Assert.Equal(ActivityOutcome.Refused, failed.Outcome);
    }

    [Fact]
    public void OtherServerMessagesKeepTheirText()
    {
        var entry = ActivityLogEntry.Parse(
            "2026-12-12 21:51:52 [WRN] CSRF: POST /api/addresses request blocked, coming from https://attacker-site.com");

        Assert.Equal("System", entry.Who);
        Assert.StartsWith("CSRF: POST /api/addresses", entry.Action);
        Assert.Equal(ActivityOutcome.Refused, entry.Outcome);
    }

    [Fact]
    public void AnUnknownLineIsShownAsItIs() =>
        Assert.Equal("something else", ActivityLogEntry.Parse("something else").Action);
}
