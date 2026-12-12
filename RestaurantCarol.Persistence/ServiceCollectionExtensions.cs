using Microsoft.Extensions.DependencyInjection;

namespace RestaurantCarol.Persistence;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Persistence layer. The DbContext only keeps the connection string
    /// (every repository opens its own connection from the pool), so it can be a Singleton.
    /// </summary>
    public static IServiceCollection AddPersistenceServices(this IServiceCollection services)
    {
        services.AddSingleton<RestaurantCarolDbContext>();
        return services;
    }
}
