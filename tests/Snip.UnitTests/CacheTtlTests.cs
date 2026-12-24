using Snip.Api.Caching;

namespace Snip.UnitTests;

public class CacheTtlTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Default = TimeSpan.FromHours(24);

    [Fact]
    public void Links_without_expiry_use_the_default_ttl()
    {
        CacheTtl.For(null, Now, Default).Should().Be(Default);
    }

    [Fact]
    public void Links_expiring_after_the_default_are_capped_at_the_default()
    {
        CacheTtl.For(Now.AddDays(30), Now, Default).Should().Be(Default);
    }

    [Fact]
    public void Links_expiring_sooner_are_cached_only_until_they_expire()
    {
        CacheTtl.For(Now.AddMinutes(10), Now, Default).Should().Be(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Expired_links_are_not_cached()
    {
        CacheTtl.For(Now, Now, Default).Should().BeNull();
        CacheTtl.For(Now.AddSeconds(-1), Now, Default).Should().BeNull();
    }
}
