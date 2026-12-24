using Microsoft.Extensions.Options;
using Snip.Api.Caching;
using Snip.Api.Links;
using Snip.UnitTests.Fakes;

namespace Snip.UnitTests;

public class LinkServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(24);

    private readonly InMemoryLinkRepository _repository = new();
    private readonly FakeLinkCache _cache = new();
    private readonly FakeClickCounter _clicks = new();
    private readonly FakeTimeProvider _time = new(Now);

    private LinkService CreateService(IShortCodeGenerator? codes = null) => new(
        _repository,
        codes ?? new SequenceCodeGenerator("abc1234"),
        _cache,
        _clicks,
        _time,
        Options.Create(new CacheOptions { DefaultTtl = DefaultTtl }));

    private Link Seed(string code, string url = "https://example.com", DateTimeOffset? expiresAt = null)
    {
        var link = new Link { Code = code, TargetUrl = url, CreatedAt = Now.AddDays(-1), ExpiresAt = expiresAt };
        _repository.Links[code] = link;
        return link;
    }

    [Fact]
    public async Task Create_saves_the_link_with_the_generated_code_and_current_time()
    {
        var link = await CreateService().CreateAsync(new CreateLinkRequest("https://example.com/long", null));

        link.Code.Should().Be("abc1234");
        link.TargetUrl.Should().Be("https://example.com/long");
        link.CreatedAt.Should().Be(Now);
        _repository.Links.Should().ContainKey("abc1234");
    }

    [Fact]
    public async Task Create_stores_expiry_in_utc()
    {
        var expiresAt = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(3));

        var link = await CreateService().CreateAsync(new CreateLinkRequest("https://example.com", expiresAt));

        link.ExpiresAt.Should().Be(expiresAt);
        link.ExpiresAt!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task Create_tries_a_new_code_when_the_first_one_is_taken()
    {
        Seed("taken01");
        var service = CreateService(new SequenceCodeGenerator("taken01", "fresh01"));

        var link = await service.CreateAsync(new CreateLinkRequest("https://example.com/new", null));

        link.Code.Should().Be("fresh01");
        _repository.Links["taken01"].TargetUrl.Should().Be("https://example.com", "the existing link must not change");
    }

    [Fact]
    public async Task Create_gives_up_after_the_maximum_number_of_collisions()
    {
        Seed("taken01");
        var service = CreateService(new SequenceCodeGenerator("taken01"));

        var create = () => service.CreateAsync(new CreateLinkRequest("https://example.com", null));

        await create.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Resolve_cache_hit_answers_from_redis_without_reading_the_database()
    {
        _cache.Entries["abc1234"] = ("https://cached.example.com", DefaultTtl);

        var result = await CreateService().ResolveAsync("abc1234");

        result.Should().Be(new ResolveResult(ResolveStatus.Found, CacheStatus.Hit, "https://cached.example.com"));
        _repository.Lookups.Should().Be(0);
        _clicks.Counts["abc1234"].Should().Be(1);
    }

    [Fact]
    public async Task Resolve_cache_miss_reads_the_database_and_fills_the_cache()
    {
        Seed("abc1234", "https://db.example.com");

        var result = await CreateService().ResolveAsync("abc1234");

        result.Should().Be(new ResolveResult(ResolveStatus.Found, CacheStatus.Miss, "https://db.example.com"));
        _cache.Entries["abc1234"].Should().Be(("https://db.example.com", DefaultTtl));
        _clicks.Counts["abc1234"].Should().Be(1);
    }

    [Fact]
    public async Task Second_resolve_is_a_cache_hit()
    {
        Seed("abc1234");
        var service = CreateService();

        await service.ResolveAsync("abc1234");
        var second = await service.ResolveAsync("abc1234");

        second.Cache.Should().Be(CacheStatus.Hit);
        _repository.Lookups.Should().Be(1);
        _clicks.Counts["abc1234"].Should().Be(2);
    }

    [Fact]
    public async Task Cache_ttl_ends_when_the_link_expires()
    {
        Seed("abc1234", expiresAt: Now.AddMinutes(10));

        await CreateService().ResolveAsync("abc1234");

        _cache.Entries["abc1234"].Ttl.Should().Be(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public async Task Resolve_keeps_working_from_the_database_when_redis_is_down()
    {
        Seed("abc1234", "https://db.example.com");
        _cache.Unavailable = true;

        var result = await CreateService().ResolveAsync("abc1234");

        result.Should().Be(new ResolveResult(ResolveStatus.Found, CacheStatus.Bypass, "https://db.example.com"));
        _cache.Entries.Should().BeEmpty();
        _clicks.Counts["abc1234"].Should().Be(1);
    }

    [Fact]
    public async Task Resolve_unknown_code_is_not_found_and_counts_nothing()
    {
        var result = await CreateService().ResolveAsync("nope123");

        result.Status.Should().Be(ResolveStatus.NotFound);
        _clicks.Counts.Should().BeEmpty();
        _cache.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Resolve_expired_link_is_gone_and_is_not_cached()
    {
        Seed("abc1234", expiresAt: Now.AddSeconds(-1));

        var result = await CreateService().ResolveAsync("abc1234");

        result.Status.Should().Be(ResolveStatus.Expired);
        _cache.Entries.Should().BeEmpty();
        _clicks.Counts.Should().BeEmpty();
    }

    [Fact]
    public async Task Link_that_expires_while_time_passes_is_gone_on_the_next_database_read()
    {
        Seed("abc1234", expiresAt: Now.AddMinutes(5));
        var service = CreateService();
        (await service.ResolveAsync("abc1234")).Status.Should().Be(ResolveStatus.Found);

        _time.Now = Now.AddMinutes(6);
        _cache.Entries.Clear(); // Redis has dropped the key: its TTL ended at the expiry time

        (await service.ResolveAsync("abc1234")).Status.Should().Be(ResolveStatus.Expired);
    }
}
