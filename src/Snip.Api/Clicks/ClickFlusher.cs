using Snip.Api.Caching;
using Snip.Api.Links;
using StackExchange.Redis;

namespace Snip.Api.Clicks;

public sealed class ClickFlusher(IConnectionMultiplexer redis, ILinkRepository links, ILogger<ClickFlusher> logger)
{
    /// <summary>Moves pending click counts from Redis to PostgreSQL. Returns the number of clicks written.</summary>
    public async Task<long> FlushAsync(CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        var codes = await db.SetMembersAsync(RedisKeys.PendingClicks);
        long total = 0;

        foreach (var member in codes)
        {
            var code = member.ToString();

            // Remove from the pending set *before* reading the counter: a click that lands in between
            // re-adds the code, so it is picked up by the next flush instead of being forgotten.
            await db.SetRemoveAsync(RedisKeys.PendingClicks, member);
            var value = await db.StringGetDeleteAsync(RedisKeys.Clicks(code));
            if (!value.TryParse(out long count) || count <= 0)
            {
                continue;
            }

            try
            {
                await links.AddClicksAsync(code, count, ct);
                total += count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Put the count back so it is retried on the next run.
                logger.LogError(ex, "Could not write {Count} clicks for {Code}; will retry", count, code);
                await db.StringIncrementAsync(RedisKeys.Clicks(code), count);
                await db.SetAddAsync(RedisKeys.PendingClicks, member);
            }
        }

        return total;
    }
}
