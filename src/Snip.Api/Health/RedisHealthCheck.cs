using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Snip.Api.Health;

/// <summary>
/// Reports Degraded (not Unhealthy) when Redis is down, because the service keeps
/// working from PostgreSQL. A load balancer should not take the instance out for it.
/// </summary>
public sealed class RedisHealthCheck(IConnectionMultiplexer redis) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var latency = await redis.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy($"Ping {latency.TotalMilliseconds:0.0} ms");
        }
        catch (RedisException ex)
        {
            return HealthCheckResult.Degraded("Redis unavailable, serving from PostgreSQL", ex);
        }
    }
}
