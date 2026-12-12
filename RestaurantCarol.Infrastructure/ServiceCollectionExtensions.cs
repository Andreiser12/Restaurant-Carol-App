using Microsoft.Extensions.DependencyInjection;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.Security;

namespace RestaurantCarol.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddScoped<ITokenService, TokenService>();
        // PasswordHasher nu are stare (campuri care se schimba), deci o singura instanta e suficienta.
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        return services;
    }
}
