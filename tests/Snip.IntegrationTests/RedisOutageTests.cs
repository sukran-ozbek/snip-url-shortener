using Snip.Api.Links;

namespace Snip.IntegrationTests;

public sealed class RedisOutageApiFactory : SnipApiFactory;

/// <summary>
/// Redis is a cache, not a dependency: with it stopped, the API must keep serving from PostgreSQL.
/// Runs on its own containers because it stops Redis.
/// </summary>
public class RedisOutageTests(RedisOutageApiFactory factory) : IClassFixture<RedisOutageApiFactory>
{
    [Fact]
    public async Task Service_keeps_working_from_postgres_when_redis_is_down()
    {
        var client = factory.CreateNonRedirectingClient();
        var cached = await client.CreateLinkAsync("https://example.com/before-outage");
        (await client.GetAsync($"/{cached.Code}")).Header("X-Cache").Should().Be("MISS");

        await factory.StopRedisAsync();

        // Redirect of a link that was cached before the outage.
        var redirect = await client.GetAsync($"/{cached.Code}");
        redirect.StatusCode.Should().Be(HttpStatusCode.Found);
        redirect.Headers.Location!.ToString().Should().Be("https://example.com/before-outage");
        redirect.Header("X-Cache").Should().Be("BYPASS");

        // New links can still be created and followed.
        var fresh = await client.CreateLinkAsync("https://example.com/during-outage");
        var freshRedirect = await client.GetAsync($"/{fresh.Code}");
        freshRedirect.StatusCode.Should().Be(HttpStatusCode.Found);
        freshRedirect.Header("X-Cache").Should().Be("BYPASS");

        // Clicks during the outage go straight to the database.
        var stats = await client.GetFromJsonAsync<LinkStatsResponse>($"/links/{fresh.Code}");
        stats!.Clicks.Should().Be(1);

        // Health reports the problem without failing the instance.
        var health = await client.GetAsync("/health");
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        (await health.Content.ReadAsStringAsync()).Should().Be("Degraded");
    }
}
