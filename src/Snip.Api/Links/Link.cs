namespace Snip.Api.Links;

public sealed class Link
{
    public long Id { get; set; }

    /// <summary>The short code used in the public URL, e.g. <c>aZ3kP9q</c>.</summary>
    public required string Code { get; set; }

    public required string TargetUrl { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Optional. After this moment the link answers 410 Gone.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>Clicks already written to the database (Redis may hold a few more that are not flushed yet).</summary>
    public long Clicks { get; set; }

    public bool IsExpired(DateTimeOffset now) => ExpiresAt is { } expiresAt && expiresAt <= now;
}
