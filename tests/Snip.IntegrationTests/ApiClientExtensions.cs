using Snip.Api.Links;

namespace Snip.IntegrationTests;

public static class ApiClientExtensions
{
    public static async Task<LinkResponse> CreateLinkAsync(this HttpClient client, string url, DateTimeOffset? expiresAt = null)
    {
        var response = await client.PostAsJsonAsync("/links", new CreateLinkRequest(url, expiresAt));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<LinkResponse>())!;
    }

    public static string? Header(this HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? values.Single() : null;
}
