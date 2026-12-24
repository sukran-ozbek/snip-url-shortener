using Snip.Api.Caching;

namespace Snip.UnitTests.Fakes;

public sealed class FakeLinkCache : ILinkCache
{
    public Dictionary<string, (string Url, TimeSpan Ttl)> Entries { get; } = new();

    /// <summary>Simulates Redis being down.</summary>
    public bool Unavailable { get; set; }

    public Task<CacheLookup> GetAsync(string code)
    {
        if (Unavailable)
        {
            return Task.FromResult(CacheLookup.Bypass);
        }

        return Task.FromResult(Entries.TryGetValue(code, out var entry) ? CacheLookup.Hit(entry.Url) : CacheLookup.Miss);
    }

    public Task SetAsync(string code, string targetUrl, TimeSpan ttl)
    {
        if (!Unavailable)
        {
            Entries[code] = (targetUrl, ttl);
        }

        return Task.CompletedTask;
    }
}
