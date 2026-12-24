namespace Snip.Api.Caching;

public enum CacheStatus
{
    /// <summary>Answered from Redis without touching PostgreSQL.</summary>
    Hit,

    /// <summary>Not in Redis: read from PostgreSQL and written back to Redis.</summary>
    Miss,

    /// <summary>Redis was unavailable: read from PostgreSQL and the cache was skipped.</summary>
    Bypass
}

public readonly record struct CacheLookup(CacheStatus Status, string? TargetUrl)
{
    public static CacheLookup Hit(string targetUrl) => new(CacheStatus.Hit, targetUrl);
    public static readonly CacheLookup Miss = new(CacheStatus.Miss, null);
    public static readonly CacheLookup Bypass = new(CacheStatus.Bypass, null);
}

/// <summary>Carries the cache result from the endpoint to the timing middleware for logging.</summary>
public static class CacheStatusHttpContextExtensions
{
    private static readonly object Key = new();

    public static void SetCacheStatus(this HttpContext http, CacheStatus status)
    {
        http.Items[Key] = status;
        http.Response.Headers["X-Cache"] = status.ToString().ToUpperInvariant();
    }

    public static CacheStatus? GetCacheStatus(this HttpContext http) =>
        http.Items.TryGetValue(Key, out var value) ? (CacheStatus)value! : null;
}
