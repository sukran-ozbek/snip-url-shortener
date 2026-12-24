using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Snip.Api.RateLimiting;

public sealed class CreateLinkRateLimitOptions
{
    public const string Section = "RateLimiting:CreateLink";

    public int PermitLimit { get; set; } = 10;
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}

public static class RateLimitingSetup
{
    public const string CreateLinkPolicy = "create-link";

    /// <summary>
    /// Fixed window per client IP on link creation (10 per minute by default), using the
    /// limiter built into ASP.NET Core. The counters live in memory, which is fine for one
    /// instance; several instances behind a load balancer would need a shared (Redis) limiter.
    /// </summary>
    public static IServiceCollection AddSnipRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CreateLinkRateLimitOptions>(configuration.GetSection(CreateLinkRateLimitOptions.Section));

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiter.AddPolicy(CreateLinkPolicy, http =>
            {
                var options = http.RequestServices.GetRequiredService<IOptions<CreateLinkRateLimitOptions>>().Value;
                var clientIp = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.PermitLimit,
                    Window = options.Window,
                    QueueLimit = 0 // reject at once rather than holding requests
                });
            });

            limiter.OnRejected = async (context, ct) =>
            {
                var http = context.HttpContext;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    http.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests.",
                        Detail = "You can create a limited number of links per minute. Try again later."
                    }
                });
            };
        });

        return services;
    }
}
