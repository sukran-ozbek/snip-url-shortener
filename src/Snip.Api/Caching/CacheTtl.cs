namespace Snip.Api.Caching;

public static class CacheTtl
{
    /// <summary>
    /// The cache entry must never outlive the link, so the TTL is the time left until expiry,
    /// capped at the default. Returns null when the link has already expired (don't cache it).
    /// </summary>
    public static TimeSpan? For(DateTimeOffset? expiresAt, DateTimeOffset now, TimeSpan defaultTtl)
    {
        if (expiresAt is null)
        {
            return defaultTtl;
        }

        var remaining = expiresAt.Value - now;
        if (remaining <= TimeSpan.Zero)
        {
            return null;
        }

        return remaining < defaultTtl ? remaining : defaultTtl;
    }
}
