using Snip.Api.Caching;
using Snip.Api.Links;
using StackExchange.Redis;

namespace Snip.Api.Clicks;

/// <summary>
/// Counts clicks with Redis INCR so a hot link doesn't turn every redirect into a database write.
/// <see cref="ClickFlusher"/> moves the counts to PostgreSQL in batches.
/// If Redis is down, the click goes straight to the database instead of being lost.
/// </summary>
public sealed class RedisClickCounter(
    IConnectionMultiplexer redis,
    ILinkRepository links,
    ILogger<RedisClickCounter> logger) : IClickCounter
{
    public async Task IncrementAsync(string code, CancellationToken ct = default)
    {
        try
        {
            var db = redis.GetDatabase();
            await Task.WhenAll(
                db.StringIncrementAsync(RedisKeys.Clicks(code)),
                db.SetAddAsync(RedisKeys.PendingClicks, code));
        }
        catch (RedisException ex)
        {
            logger.LogWarning("Redis unavailable, writing click for {Code} to the database: {Error}", code, ex.Message);
            await links.AddClicksAsync(code, 1, ct);
        }
    }

    public async Task<long> GetPendingAsync(string code)
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync(RedisKeys.Clicks(code));
            return value.TryParse(out long pending) ? pending : 0;
        }
        catch (RedisException)
        {
            return 0;
        }
    }
}
