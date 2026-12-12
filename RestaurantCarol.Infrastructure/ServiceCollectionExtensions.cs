using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.FileStorage;
using RestaurantCarol.Infrastructure.ResponseHandling;
using RestaurantCarol.Infrastructure.Security;

namespace RestaurantCarol.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddScoped<ITokenService, TokenService>();
        // PasswordHasher has no state (fields that change), so a single instance is enough.
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        // Saving the uploaded dish images (signature check + steganography protection), per request.
        services.AddScoped<ImageUploadService>();
        // Validation errors of the requests are sent in an Envelope too (instead of ProblemDetails).
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = EnvelopeValidation.CreateInvalidModelStateResponse;
            // no ProblemDetails for the bodiless 4xx results (e.g. 415): UseEnvelopeStatusCodePages answers them
            options.SuppressMapClientErrors = true;
        });
        return services;
    }
}
