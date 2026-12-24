namespace Snip.Api.Caching;

public static class RedisKeys
{
    public static string Link(string code) => $"snip:link:{code}";
    public static string Clicks(string code) => $"snip:clicks:{code}";

    /// <summary>Set of codes whose click counters have not been flushed to PostgreSQL yet.</summary>
    public const string PendingClicks = "snip:clicks:pending";
}
