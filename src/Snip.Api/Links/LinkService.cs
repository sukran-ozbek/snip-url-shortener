namespace Snip.Api.Links;

public enum ResolveStatus
{
    Found,
    NotFound,
    Expired
}

public sealed record ResolveResult(ResolveStatus Status, string? TargetUrl = null);

public sealed class LinkService(
    ILinkRepository links,
    IShortCodeGenerator codes,
    TimeProvider time)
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

    public async Task<ResolveResult> ResolveAsync(string code, CancellationToken ct = default)
    {
        var link = await links.FindByCodeAsync(code, ct);
        if (link is null)
        {
            return new ResolveResult(ResolveStatus.NotFound);
        }

        if (link.IsExpired(time.GetUtcNow()))
        {
            return new ResolveResult(ResolveStatus.Expired);
        }

        await links.AddClicksAsync(code, 1, ct);
        return new ResolveResult(ResolveStatus.Found, link.TargetUrl);
    }

    public Task<Link?> GetAsync(string code, CancellationToken ct = default) => links.FindByCodeAsync(code, ct);
}
