namespace Snip.Api.Links;

public interface ILinkRepository
{
    Task<Link?> FindByCodeAsync(string code, CancellationToken ct = default);

    /// <summary>Saves a new link. Returns false when the code is already taken.</summary>
    Task<bool> TryAddAsync(Link link, CancellationToken ct = default);

    Task AddClicksAsync(string code, long count, CancellationToken ct = default);
}
