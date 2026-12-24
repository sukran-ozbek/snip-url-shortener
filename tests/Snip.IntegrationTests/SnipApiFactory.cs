using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Snip.Api.Data;
using StackExchange.Redis;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Snip.IntegrationTests;

/// <summary>
/// Boots the real API against throwaway PostgreSQL and Redis containers, so the tests run
/// the same SQL, migrations and Redis commands as production. Requires Docker.
/// </summary>
public class SnipApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("snip_tests")
        .WithUsername("snip")
        .WithPassword("snip")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .Build();

    /// <summary>High by default so ordinary tests never hit the limit.</summary>
    protected virtual int CreateLinkPermitLimit => 10_000;

    public Task InitializeAsync() => Task.WhenAll(_db.StartAsync(), _redis.StartAsync());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
        await _redis.DisposeAsync();
    }

    public Task StopRedisAsync() => _redis.StopAsync();

    public HttpClient CreateNonRedirectingClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public IDatabase Redis => Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();

    public async Task WithDbAsync(Func<SnipDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SnipDbContext>());
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _db.GetConnectionString(),
                ["ConnectionStrings:Redis"] = _redis.GetConnectionString(),
                ["Database:MigrateOnStartup"] = "true",
                ["RateLimiting:CreateLink:PermitLimit"] = CreateLinkPermitLimit.ToString(),
                // Tests flush clicks by hand, so the background timer must not race them.
                ["Clicks:FlushInterval"] = "01:00:00"
            });
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<SnipApiFactory>
{
    public const string Name = "api";
}
