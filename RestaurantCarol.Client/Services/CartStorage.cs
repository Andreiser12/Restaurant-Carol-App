using Microsoft.JSInterop;

namespace RestaurantCarol.Client.Services;

/// <summary>Where the cart is kept between visits (the browser's localStorage in the site; nothing in the unit tests).</summary>
public interface ICartStorage
{
    string? Load();
    void Save(string json);
}

/// <summary>
/// The cart in the browser's localStorage: it stays after the site is closed and opened again.
/// In Blazor WebAssembly the JavaScript calls can be synchronous (IJSInProcessRuntime),
/// so the cart is there as soon as the page starts, without waiting.
/// </summary>
public class LocalStorageCartStorage : ICartStorage
{
    public const string Key = "carol-cart";

    private readonly IJSInProcessRuntime? _js;

    public LocalStorageCartStorage(IJSRuntime js)
    {
        _js = js as IJSInProcessRuntime;
    }

    public string? Load()
    {
        try { return _js?.Invoke<string?>("localStorage.getItem", Key); }
        catch (JSException) { return null; }   // storage disabled by the browser: the cart only lives in memory
    }

    public void Save(string json)
    {
        try { _js?.InvokeVoid("localStorage.setItem", Key, json); }
        catch (JSException) { }
    }
}
