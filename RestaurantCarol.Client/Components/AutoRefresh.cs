namespace RestaurantCarol.Client.Components;

/// <summary>
/// Reincarca periodic o lista (ecranul din bucatarie si cel al livratorului stau deschise ore intregi).
/// PeriodicTimer asteapta intervalul fara sa blocheze firul (await), iar CancellationToken
/// opreste bucla cand utilizatorul paraseste pagina (Dispose).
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
            // pagina a fost inchisa: oprire normala
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
