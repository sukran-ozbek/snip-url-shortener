using Microsoft.Extensions.Options;
using Snip.Api.Caching;
using Snip.Api.Clicks;

namespace Snip.Api.Links;

public enum ResolveStatus
{
    Found,
    NotFound,
    Expired
}

public sealed record ResolveResult(ResolveStatus Status, CacheStatus Cache, string? TargetUrl = null);

public sealed class LinkService(
    ILinkRepository links,
    IShortCodeGenerator codes,
    ILinkCache cache,
    IClickCounter clicks,
    TimeProvider time,
    IOptions<CacheOptions> cacheOptions)
{
    public const int MaxCodeAttempts = 5;

    /// <summary>Creates a link. The request must already be validated with <see cref="LinkValidation"/>.</summary>
    public async Task<Link> CreateAsync(CreateLinkRequest request, CancellationToken ct = default)
    {
        for (var attempt = 1; attempt <= MaxCodeAttempts; attempt++)
        {
            var link = new Link
            {
                Code = codes.Generate(),
                TargetUrl = request.Url!,
                CreatedAt = time.GetUtcNow(),
                ExpiresAt = request.ExpiresAt?.ToUniversalTime()
            };

            if (await links.TryAddAsync(link, ct))
            {
                return link;
            }
        }

        throw new InvalidOperationException($"Could not generate a unique short code in {MaxCodeAttempts} attempts.");
    }

    /// <summary>Cache-aside lookup: Redis first, then PostgreSQL, then write the result back to Redis.</summary>
    public async Task<ResolveResult> ResolveAsync(string code, CancellationToken ct = default)
    {
        var lookup = await cache.GetAsync(code);
        if (lookup.Status == CacheStatus.Hit)
        {
            // The entry's TTL ends at the link's expiry, so a hit is always a live link.
            await clicks.IncrementAsync(code, ct);
            return new ResolveResult(ResolveStatus.Found, CacheStatus.Hit, lookup.TargetUrl);
        }

        var link = await links.FindByCodeAsync(code, ct);
        if (link is null)
        {
            return new ResolveResult(ResolveStatus.NotFound, lookup.Status);
        }

        var now = time.GetUtcNow();
        if (link.IsExpired(now))
        {
            return new ResolveResult(ResolveStatus.Expired, lookup.Status);
        }

        // Skip the write when Redis just failed: it would only fail again and add latency.
        if (lookup.Status == CacheStatus.Miss
            && CacheTtl.For(link.ExpiresAt, now, cacheOptions.Value.DefaultTtl) is { } ttl)
        {
            await cache.SetAsync(code, link.TargetUrl, ttl);
        }

        await clicks.IncrementAsync(code, ct);
        return new ResolveResult(ResolveStatus.Found, lookup.Status, link.TargetUrl);
    }

    public Task<Link?> GetAsync(string code, CancellationToken ct = default) => links.FindByCodeAsync(code, ct);

    public Task<long> GetPendingClicksAsync(string code) => clicks.GetPendingAsync(code);
}
