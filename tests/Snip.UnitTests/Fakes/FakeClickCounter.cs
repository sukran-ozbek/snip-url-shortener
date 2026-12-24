using Snip.Api.Clicks;

namespace Snip.UnitTests.Fakes;

public sealed class FakeClickCounter : IClickCounter
{
    public Dictionary<string, long> Counts { get; } = new();

    public Task IncrementAsync(string code, CancellationToken ct = default)
    {
        Counts[code] = Counts.GetValueOrDefault(code) + 1;
        return Task.CompletedTask;
    }

    public Task<long> GetPendingAsync(string code) => Task.FromResult(Counts.GetValueOrDefault(code));
}
