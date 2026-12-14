using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;
using RestaurantCarol.Client;
using RestaurantCarol.Client.Auth;
using RestaurantCarol.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The API over HTTPS: the site sends the HSTS header, so the browser uses only HTTPS on localhost.
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "https://localhost:7243/";
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBaseUrl) });

builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddScoped<IAuthHttpClient, AuthHttpClient>();
builder.Services.AddScoped<IMenuHttpClient, MenuHttpClient>();
builder.Services.AddScoped<IOrderHttpClient, OrderHttpClient>();
builder.Services.AddScoped<IAddressHttpClient, AddressHttpClient>();
builder.Services.AddScoped<IDishAdminHttpClient, DishAdminHttpClient>();
builder.Services.AddScoped<ILogsHttpClient, LogsHttpClient>();
builder.Services.AddScoped<ICartStorage, LocalStorageCartStorage>();
builder.Services.AddScoped<CartService>();

// MudBlazor: the UI components, dialogs and snackbars (short notifications at the bottom of the page).
builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomCenter;
    config.SnackbarConfiguration.VisibleStateDuration = 4000;
});

await builder.Build().RunAsync();
