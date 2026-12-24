using Snip.Api.Links;

namespace Snip.UnitTests.Fakes;

public sealed class InMemoryLinkRepository : ILinkRepository
{
    public Dictionary<string, Link> Links { get; } = new();
    public int Lookups { get; private set; }

    public Task<Link?> FindByCodeAsync(string code, CancellationToken ct = default)
    {
        Lookups++;
        return Task.FromResult(Links.GetValueOrDefault(code));
    }

    public Task<bool> TryAddAsync(Link link, CancellationToken ct = default) =>
        Task.FromResult(Links.TryAdd(link.Code, link));

    public Task AddClicksAsync(string code, long count, CancellationToken ct = default)
    {
        if (Links.TryGetValue(code, out var link))
        {
            link.Clicks += count;
        }

        return Task.CompletedTask;
    }
}
