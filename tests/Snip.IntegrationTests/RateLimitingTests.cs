using Snip.Api.Links;

namespace Snip.IntegrationTests;

public sealed class LowLimitApiFactory : SnipApiFactory
{
    protected override int CreateLinkPermitLimit => 3;
}

public class RateLimitingTests(LowLimitApiFactory factory) : IClassFixture<LowLimitApiFactory>
{
    [Fact]
    public async Task Link_creation_is_limited_per_client_and_answers_429_with_retry_after()
    {
        var client = factory.CreateClient();
        var request = new CreateLinkRequest("https://example.com/limited", null);

        for (var i = 0; i < 3; i++)
        {
            (await client.PostAsJsonAsync("/links", request)).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var rejected = await client.PostAsJsonAsync("/links", request);

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.Should().NotBeNull();
        rejected.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Redirects_are_not_rate_limited()
    {
        var client = factory.CreateNonRedirectingClient();
        var code = await factory.WithDbAsync_CreateLinkAsync();

        for (var i = 0; i < 10; i++)
        {
            (await client.GetAsync($"/{code}")).StatusCode.Should().Be(HttpStatusCode.Found);
        }
    }
}

internal static class LowLimitFactoryExtensions
{
    // Seeds through the database so this test doesn't use up the POST budget of the other one.
    public static async Task<string> WithDbAsync_CreateLinkAsync(this SnipApiFactory factory)
    {
        var code = "redir" + Random.Shared.Next(10_000, 99_999);
        await factory.WithDbAsync(async db =>
        {
            db.Links.Add(new Link { Code = code, TargetUrl = "https://example.com/free", CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        });
        return code;
    }
}
