namespace Snip.Api.Clicks;

public interface IClickCounter
{
    Task IncrementAsync(string code, CancellationToken ct = default);

    /// <summary>Clicks counted in Redis but not yet written to PostgreSQL.</summary>
    Task<long> GetPendingAsync(string code);
}
