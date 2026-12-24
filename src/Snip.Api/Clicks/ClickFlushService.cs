using StackExchange.Redis;

namespace Snip.Api.Clicks;

public sealed class ClickFlushOptions
{
    public const string Section = "Clicks";

    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(10);
}

/// <summary>Runs <see cref="ClickFlusher"/> on a timer.</summary>
public sealed class ClickFlushService(
    IServiceScopeFactory scopes,
    Microsoft.Extensions.Options.IOptions<ClickFlushOptions> options,
    ILogger<ClickFlushService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.FlushInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var flushed = await scope.ServiceProvider.GetRequiredService<ClickFlusher>().FlushAsync(stoppingToken);
                if (flushed > 0)
                {
                    logger.LogInformation("Flushed {Count} clicks to the database", flushed);
                }
            }
            catch (RedisException ex)
            {
                // Redis is down: nothing is pending there, clicks are going straight to the database.
                logger.LogDebug(ex, "Skipping click flush, Redis unavailable");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Click flush failed");
            }
        }
    }
}
