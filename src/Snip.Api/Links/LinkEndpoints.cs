using Snip.Api.Caching;
using Snip.Api.RateLimiting;

namespace Snip.Api.Links;

public static class LinkEndpoints
{
    // Codes are Base62; the constraint keeps paths like /favicon.ico from reaching the database.
    private const string CodeRoute = "{code:regex(^[0-9A-Za-z]{{4,16}}$)}";

    public static IEndpointRouteBuilder MapLinkEndpoints(this IEndpointRouteBuilder app)
    {
        var links = app.MapGroup("/links").WithTags("Links");

        links.MapPost("/", CreateAsync)
            .WithName("CreateLink")
            .WithSummary("Shorten a URL")
            .RequireRateLimiting(RateLimitingSetup.CreateLinkPolicy)
            .Produces<LinkResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        links.MapGet($"/{CodeRoute}", GetStatsAsync)
            .WithName("GetLinkStats")
            .WithSummary("Get a link and its click count")
            .Produces<LinkStatsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet($"/{CodeRoute}", RedirectAsync)
            .WithName("FollowLink")
            .WithTags("Redirect")
            .WithSummary("Redirect to the original URL")
            .Produces(StatusCodes.Status302Found)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status410Gone);

        return app;
    }

    private static async Task<IResult> CreateAsync(
        CreateLinkRequest request, LinkService service, TimeProvider time, HttpContext http, CancellationToken ct)
    {
        var errors = LinkValidation.Validate(request, time.GetUtcNow());
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var link = await service.CreateAsync(request, ct);
        var response = new LinkResponse(link.Code, ShortUrl(http, link.Code), link.TargetUrl, link.CreatedAt, link.ExpiresAt);
        return Results.Created($"/links/{link.Code}", response);
    }

    private static async Task<IResult> GetStatsAsync(string code, LinkService service, TimeProvider time, CancellationToken ct)
    {
        var link = await service.GetAsync(code, ct);
        if (link is null)
        {
            return Results.NotFound();
        }

        // Clicks in the database plus the ones still waiting in Redis.
        var clicks = link.Clicks + await service.GetPendingClicksAsync(code);
        return Results.Ok(new LinkStatsResponse(
            link.Code, link.TargetUrl, clicks, link.CreatedAt, link.ExpiresAt, link.IsExpired(time.GetUtcNow())));
    }

    private static async Task<IResult> RedirectAsync(string code, LinkService service, HttpContext http, CancellationToken ct)
    {
        var result = await service.ResolveAsync(code, ct);
        http.SetCacheStatus(result.Cache);

        // 302, not 301: browsers cache permanent redirects and would skip the click counter.
        return result.Status switch
        {
            ResolveStatus.Found => Results.Redirect(result.TargetUrl!),
            ResolveStatus.Expired => Results.Problem(statusCode: StatusCodes.Status410Gone, title: "This link has expired."),
            _ => Results.NotFound()
        };
    }

    private static string ShortUrl(HttpContext http, string code)
    {
        var configured = http.RequestServices.GetRequiredService<IConfiguration>()["Snip:PublicBaseUrl"];
        var baseUrl = string.IsNullOrWhiteSpace(configured)
            ? $"{http.Request.Scheme}://{http.Request.Host}"
            : configured.TrimEnd('/');
        return $"{baseUrl}/{code}";
    }
}
