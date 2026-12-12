using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Application.Pricing;
using RestaurantCarol.Application.Settings;

namespace RestaurantCarol.Application;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Application layer: the Context classes (one per business area) and their helpers.
    /// The contexts are Scoped (a new instance for every HTTP request, like the repositories they use);
    /// the order settings and the price calculator have no state that changes, so they are Singletons.
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        var orderSettings = configuration.GetSection(OrderSettings.SectionName).Get<OrderSettings>() ?? new OrderSettings();
        services.AddSingleton(orderSettings);
        services.AddSingleton<OrderPricingCalculator>();

        services.AddScoped<IAuthContext, AuthContext>();
        services.AddScoped<MenuContext>();
        services.AddScoped<AddressContext>();
        services.AddScoped<OrderContext>();
        return services;
    }
}
