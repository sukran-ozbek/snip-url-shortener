namespace Snip.Api.Caching;

public interface ILinkCache
{
    /// <summary>Never throws: a Redis failure is reported as <see cref="CacheStatus.Bypass"/>.</summary>
    Task<CacheLookup> GetAsync(string code);

    /// <summary>Never throws: a Redis failure is logged and ignored.</summary>
    Task SetAsync(string code, string targetUrl, TimeSpan ttl);
}
