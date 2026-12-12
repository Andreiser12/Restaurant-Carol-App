namespace RestaurantCarol.Client.Components;

/// <summary>
/// Reloads a list periodically (the kitchen and delivery driver screens stay open for hours).
/// PeriodicTimer waits for the interval without blocking the thread (await), and the CancellationToken
/// stops the loop when the user leaves the page (Dispose).
/// </summary>
public sealed class AutoRefresh : IDisposable
{
    private readonly CancellationTokenSource _cts = new();

    public AutoRefresh(TimeSpan interval, Func<Task> refresh)
    {
        _ = RunAsync(interval, refresh, _cts.Token);
    }

    private static async Task RunAsync(TimeSpan interval, Func<Task> refresh, CancellationToken token)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                await refresh();
            }
        }
        catch (OperationCanceledException)
        {
            // the page was closed: normal stop
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
