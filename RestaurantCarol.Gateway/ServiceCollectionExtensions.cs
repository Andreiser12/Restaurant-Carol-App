using Microsoft.Extensions.DependencyInjection;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Captcha;
using RestaurantCarol.Gateway.Payment;
using RestaurantCarol.Gateway.Repositories;

namespace RestaurantCarol.Gateway;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Gateway layer: the repositories (implementations of the Domain interfaces, with
    /// stored procedures) and the external services (Stripe, Google reCAPTCHA). All Scoped: one per HTTP request.
    /// </summary>
    public static IServiceCollection AddGatewayServices(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMenuRepository, MenuRepository>();
        services.AddScoped<IAddressRepository, AddressRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPaymentGateway, StripePaymentGateway>();
        // HttpClient managed by the framework (connection reuse), with a time limit for the call to Google.
        services.AddHttpClient<ICaptchaVerifier, RecaptchaVerifier>(client => client.Timeout = TimeSpan.FromSeconds(10));
        return services;
    }
}
