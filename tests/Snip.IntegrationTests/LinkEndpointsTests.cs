using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Snip.Api.Caching;
using Snip.Api.Clicks;
using Snip.Api.Links;

namespace Snip.IntegrationTests;

[Collection(ApiCollection.Name)]
public class LinkEndpointsTests(SnipApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateNonRedirectingClient();

    [Fact]
    public async Task Post_creates_a_link_and_returns_its_short_url()
    {
        var response = await _client.PostAsJsonAsync("/links", new CreateLinkRequest("https://example.com/some/long/path", null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var link = await response.Content.ReadFromJsonAsync<LinkResponse>();
        link!.Code.Should().MatchRegex("^[0-9A-Za-z]{7}$");
        link.ShortUrl.Should().EndWith("/" + link.Code);
        link.Url.Should().Be("https://example.com/some/long/path");
        response.Headers.Location!.ToString().Should().Be($"/links/{link.Code}");
    }

    [Fact]
    public async Task Post_with_an_invalid_url_returns_a_validation_problem()
    {
        var response = await _client.PostAsJsonAsync("/links", new CreateLinkRequest("javascript:alert(1)", null));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        problem!.Errors.Should().ContainKey("url");
    }

    [Fact]
    public async Task First_redirect_is_a_cache_miss_and_the_second_a_hit()
    {
        var link = await _client.CreateLinkAsync("https://example.com/cached");

        var first = await _client.GetAsync($"/{link.Code}");
        var second = await _client.GetAsync($"/{link.Code}");

        first.StatusCode.Should().Be(HttpStatusCode.Found);
        first.Headers.Location!.ToString().Should().Be("https://example.com/cached");
        first.Header("X-Cache").Should().Be("MISS");

        second.StatusCode.Should().Be(HttpStatusCode.Found);
        second.Headers.Location!.ToString().Should().Be("https://example.com/cached");
        second.Header("X-Cache").Should().Be("HIT");
    }

    [Fact]
    public async Task Responses_carry_a_server_timing_header()
    {
        var link = await _client.CreateLinkAsync("https://example.com/timing");

        var response = await _client.GetAsync($"/{link.Code}");

        response.Header("Server-Timing").Should().MatchRegex(@"^app;dur=\d+\.\d{2}$");
    }

    [Fact]
    public async Task Unknown_code_returns_404_problem()
    {
        var response = await _client.GetAsync("/doesNotExist1");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Expired_link_returns_410_gone()
    {
        await factory.WithDbAsync(async db =>
        {
            db.Links.Add(new Link
            {
                Code = "expired1",
                TargetUrl = "https://example.com/old",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1)
            });
            await db.SaveChangesAsync();
        });

        var response = await _client.GetAsync("/expired1");

        response.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await factory.Redis.KeyExistsAsync(RedisKeys.Link("expired1"))).Should().BeFalse();
    }

    [Fact]
    public async Task Cache_entry_expires_together_with_the_link()
    {
        var link = await _client.CreateLinkAsync("https://example.com/soon", DateTimeOffset.UtcNow.AddHours(1));

        await _client.GetAsync($"/{link.Code}");

        var ttl = await factory.Redis.KeyTimeToLiveAsync(RedisKeys.Link(link.Code));
        ttl.Should().NotBeNull();
        ttl!.Value.Should().BeCloseTo(TimeSpan.FromHours(1), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Clicks_are_counted_in_redis_and_flushed_to_the_database()
    {
        var link = await _client.CreateLinkAsync("https://example.com/popular");
        for (var i = 0; i < 3; i++)
        {
            (await _client.GetAsync($"/{link.Code}")).StatusCode.Should().Be(HttpStatusCode.Found);
        }

        var beforeFlush = await _client.GetFromJsonAsync<LinkStatsResponse>($"/links/{link.Code}");
        beforeFlush!.Clicks.Should().Be(3, "stats add the clicks still waiting in Redis");

        await factory.WithScopeAsync(sp => sp.GetRequiredService<ClickFlusher>().FlushAsync());

        (await factory.Redis.KeyExistsAsync(RedisKeys.Clicks(link.Code))).Should().BeFalse();
        await factory.WithDbAsync(async db =>
        {
            var stored = db.Links.Single(l => l.Code == link.Code);
            stored.Clicks.Should().Be(3);
            await Task.CompletedTask;
        });
        var afterFlush = await _client.GetFromJsonAsync<LinkStatsResponse>($"/links/{link.Code}");
        afterFlush!.Clicks.Should().Be(3);
    }

    [Fact]
    public async Task Stats_for_an_unknown_code_return_404()
    {
        var response = await _client.GetAsync("/links/unknown12");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Health_is_healthy_when_postgres_and_redis_are_up()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }
}
