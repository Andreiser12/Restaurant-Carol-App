using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RestaurantCarol.Client;
using RestaurantCarol.Client.Auth;
using RestaurantCarol.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// API-ul pe HTTPS: site-ul trimite antetul HSTS, deci browserul foloseste doar HTTPS pe localhost.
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
builder.Services.AddScoped<CartService>();

await builder.Build().RunAsync();
