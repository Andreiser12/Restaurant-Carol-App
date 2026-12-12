using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RestaurantCarol.Infrastructure.Logging;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Limitarea cererilor (rate limiting): fiecare client (adresa IP) poate face cel mult
/// <see cref="PermitLimit"/> cereri catre API intr-un interval de <see cref="Window"/>.
/// Cererile in plus sunt blocate temporar (raspuns 429 Too Many Requests) pana se termina intervalul,
/// iar antetul Retry-After spune dupa cate secunde se poate incerca din nou.
/// Protejeaza impotriva atacurilor de tip forta bruta (ghicirea parolelor) si a supraincarcarii serverului.
/// </summary>
public static class RateLimitingSetup
{
    public const int PermitLimit = 100;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                // Doar cererile catre API; fisierele statice (ex: imaginile din /uploads) nu se numara.
                if (!context.Request.Path.StartsWithSegments("/api"))
                    return RateLimitPartition.GetNoLimiter("static");

                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitLimit,
                    Window = Window,
                    QueueLimit = 0,              // nu se pun in asteptare: cererile in plus sunt respinse imediat
                    AutoReplenishment = true
                });
            });

            options.OnRejected = async (rejected, cancellationToken) =>
            {
                var context = rejected.HttpContext;
                var retryAfter = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
                    ? (int)Math.Ceiling(wait.TotalSeconds)
                    : (int)Window.TotalSeconds;
                context.Response.Headers.RetryAfter = retryAfter.ToString();

                context.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(ActivityLog.Category)
                    .LogWarning("Rate limiting: clientul {Client} a depasit {Limit} cereri/minut, blocat {Seconds} s ({Method} {Path})",
                        ClientKey(context), PermitLimit, retryAfter, context.Request.Method, context.Request.Path.Value);

                await context.Response.WriteAsJsonAsync(new
                {
                    message = $"Prea multe cereri. Incearca din nou peste {retryAfter} secunde."
                }, cancellationToken);
            };
        });
    }

    /// <summary>Identificarea clientului: adresa IP de la care vine cererea.</summary>
    public static string ClientKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "necunoscut";
}
