namespace Snip.Api.Links;

/// <param name="Url">The long URL to shorten. Must be an absolute http or https URL.</param>
/// <param name="ExpiresAt">Optional expiry. After it, the short link answers 410 Gone.</param>
public sealed record CreateLinkRequest(string? Url, DateTimeOffset? ExpiresAt);

public sealed record LinkResponse(
    string Code,
    string ShortUrl,
    string Url,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt);

public sealed record LinkStatsResponse(
    string Code,
    string Url,
    long Clicks,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    bool Expired);
