using Snip.Api.Links;

namespace Snip.UnitTests;

public class LinkValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://example.com/path?q=1#top")]
    [InlineData("https://sub.example.co.uk:8443/a/b")]
    public void Absolute_http_and_https_urls_are_valid(string url)
    {
        LinkValidation.Validate(new CreateLinkRequest(url, null), Now).Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Url_is_required(string? url)
    {
        LinkValidation.Validate(new CreateLinkRequest(url, null), Now).Should().ContainKey("url");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/relative/path")]
    [InlineData("example.com")]
    public void Non_http_or_relative_urls_are_rejected(string url)
    {
        LinkValidation.Validate(new CreateLinkRequest(url, null), Now).Should().ContainKey("url");
    }

    [Fact]
    public void Urls_longer_than_the_limit_are_rejected()
    {
        var url = "https://example.com/" + new string('a', LinkValidation.MaxUrlLength);

        LinkValidation.Validate(new CreateLinkRequest(url, null), Now).Should().ContainKey("url");
    }

    [Fact]
    public void Expiry_in_the_past_is_rejected()
    {
        var errors = LinkValidation.Validate(new CreateLinkRequest("https://example.com", Now.AddMinutes(-1)), Now);

        errors.Should().ContainKey("expiresAt");
    }

    [Fact]
    public void Expiry_in_the_future_is_accepted()
    {
        LinkValidation.Validate(new CreateLinkRequest("https://example.com", Now.AddDays(1)), Now).Should().BeEmpty();
    }
}
