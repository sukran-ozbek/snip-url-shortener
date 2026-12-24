using StackExchange.Redis;

namespace Snip.Api.Caching;

/// <summary>
/// Cache-aside store for code → target URL. Redis is an optimisation, not a dependency:
/// every failure is swallowed so redirects keep working from PostgreSQL when Redis is down.
/// </summary>
public sealed class RedisLinkCache(IConnectionMultiplexer redis, ILogger<RedisLinkCache> logger) : ILinkCache
{
    public async Task<CacheLookup> GetAsync(string code)
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync(RedisKeys.Link(code));
            return value.HasValue ? CacheLookup.Hit(value.ToString()) : CacheLookup.Miss;
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable, reading link {Code} from the database", code);
            return CacheLookup.Bypass;
        }
    }

    public async Task SetAsync(string code, string targetUrl, TimeSpan ttl)
    {
        try
        {
            await redis.GetDatabase().StringSetAsync(RedisKeys.Link(code), targetUrl, ttl);
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Could not cache link {Code}", code);
        }
    }
}
