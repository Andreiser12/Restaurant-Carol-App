using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RestaurantCarol.Application.Logging;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Rate limiting: each client (IP address) can make at most
/// <see cref="PermitLimit"/> requests to the API within <see cref="Window"/>.
/// Further requests are blocked temporarily (429 Too Many Requests response) until the window ends,
/// and the Retry-After header says after how many seconds to try again.
/// It protects against brute-force attacks (password guessing) and server overload.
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
                // Only API requests; static files (e.g. the images in /uploads) are not counted.
                if (!context.Request.Path.StartsWithSegments("/api"))
                    return RateLimitPartition.GetNoLimiter("static");

                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitLimit,
                    Window = Window,
                    QueueLimit = 0,              // no queueing: extra requests are rejected immediately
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
                    .LogWarning("Rate limiting: client {Client} exceeded {Limit} requests/minute, blocked for {Seconds} s ({Method} {Path})",
                        ClientKey(context), PermitLimit, retryAfter, context.Request.Method, context.Request.Path.Value);

                await context.Response.WriteAsJsonAsync(
                    Envelope.Error($"Too many requests. Try again in {retryAfter} seconds."), cancellationToken);
            };
        });
    }

    /// <summary>Identifies the client: the IP address the request comes from.</summary>
    public static string ClientKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
