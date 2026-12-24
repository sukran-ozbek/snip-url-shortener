using System.Diagnostics;
using System.Globalization;
using Snip.Api.Caching;

namespace Snip.Api.Middleware;

/// <summary>
/// Measures every request, logs method, path, status, duration and cache result,
/// and exposes the duration to clients in a standard <c>Server-Timing</c> header.
/// Registered first so the time includes everything else in the pipeline.
/// </summary>
public sealed class RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var start = Stopwatch.GetTimestamp();

        // Headers can only be added before the response starts, so set it from OnStarting.
        context.Response.OnStarting(() =>
        {
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            context.Response.Headers["Server-Timing"] = $"app;dur={elapsed.ToString("0.00", CultureInfo.InvariantCulture)}";
            return Task.CompletedTask;
        });

        try
        {
            await next(context);
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var cache = context.GetCacheStatus()?.ToString().ToUpperInvariant() ?? "-";

            logger.LogInformation(
                "{Method} {Path} responded {StatusCode} in {ElapsedMs:0.00} ms (cache: {Cache})",
                context.Request.Method,
                context.Request.Path.Value,
                context.Response.StatusCode,
                elapsed,
                cache);
        }
    }
}

public static class RequestTimingMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestTiming(this IApplicationBuilder app) =>
        app.UseMiddleware<RequestTimingMiddleware>();
}
