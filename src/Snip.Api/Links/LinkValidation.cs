namespace Snip.Api.Links;

public static class LinkValidation
{
    public const int MaxUrlLength = 2048;

    /// <summary>Returns field errors in the shape <c>Results.ValidationProblem</c> expects; empty when valid.</summary>
    public static Dictionary<string, string[]> Validate(CreateLinkRequest request, DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Url))
        {
            errors["url"] = ["URL is required."];
        }
        else if (request.Url.Length > MaxUrlLength)
        {
            errors["url"] = [$"URL must be at most {MaxUrlLength} characters."];
        }
        else if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
                 || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                 || string.IsNullOrEmpty(uri.Host))
        {
            // Blocks javascript:, data:, file: and relative URLs.
            errors["url"] = ["URL must be an absolute http or https address."];
        }

        if (request.ExpiresAt is { } expiresAt && expiresAt <= now)
        {
            errors["expiresAt"] = ["Expiry must be in the future."];
        }

        return errors;
    }
}
