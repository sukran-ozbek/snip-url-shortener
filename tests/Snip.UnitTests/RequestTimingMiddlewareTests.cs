using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Snip.Api.Caching;
using Snip.Api.Middleware;

namespace Snip.UnitTests;

public class RequestTimingMiddlewareTests
{
    [Fact]
    public async Task Logs_method_path_status_and_cache_result()
    {
        var logger = new CapturingLogger();
        var middleware = new RequestTimingMiddleware(ctx =>
        {
            ctx.SetCacheStatus(CacheStatus.Hit);
            ctx.Response.StatusCode = StatusCodes.Status302Found;
            return Task.CompletedTask;
        }, logger);

        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/abc1234";

        await middleware.InvokeAsync(context);

        logger.Messages.Should().ContainSingle()
            .Which.Should().StartWith("GET /abc1234 responded 302 in ").And.EndWith("(cache: HIT)");
        context.Response.Headers["X-Cache"].ToString().Should().Be("HIT");
    }

    [Fact]
    public async Task Still_logs_when_the_next_middleware_throws()
    {
        var logger = new CapturingLogger();
        var middleware = new RequestTimingMiddleware(_ => throw new InvalidOperationException("boom"), logger);
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/links";

        var invoke = () => middleware.InvokeAsync(context);

        await invoke.Should().ThrowAsync<InvalidOperationException>();
        logger.Messages.Should().ContainSingle().Which.Should().Contain("POST /links").And.EndWith("(cache: -)");
    }

    private sealed class CapturingLogger : ILogger<RequestTimingMiddleware>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
