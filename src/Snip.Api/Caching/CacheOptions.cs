namespace Snip.Api.Caching;

public sealed class CacheOptions
{
    public const string Section = "Cache";

    /// <summary>How long a link without an expiry stays in Redis after a miss.</summary>
    public TimeSpan DefaultTtl { get; set; } = TimeSpan.FromHours(24);
}
