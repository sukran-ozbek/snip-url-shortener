using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Snip.Api.Caching;
using Snip.Api.Clicks;
using Snip.Api.Data;
using Snip.Api.Health;
using Snip.Api.Links;
using Snip.Api.Middleware;
using Snip.Api.RateLimiting;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.UseDatabaseUrlFromEnvironment();

builder.Services.AddDbContext<SnipDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

// One multiplexer for the whole app, as StackExchange.Redis recommends.
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var options = ConfigurationOptions.Parse(sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")!);
    options.AbortOnConnectFail = false;           // start even if Redis is down; reconnect in the background
    options.BacklogPolicy = BacklogPolicy.FailFast; // while disconnected, fail at once instead of queueing
    options.ConnectTimeout = 2000;
    options.AsyncTimeout = 1000;
    options.SyncTimeout = 1000;
    return ConnectionMultiplexer.Connect(options);
});

builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection(CacheOptions.Section));
builder.Services.Configure<ClickFlushOptions>(builder.Configuration.GetSection(ClickFlushOptions.Section));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IShortCodeGenerator>(new ShortCodeGenerator());
builder.Services.AddSingleton<ILinkCache, RedisLinkCache>();
builder.Services.AddScoped<ILinkRepository, EfLinkRepository>();
builder.Services.AddScoped<IClickCounter, RedisClickCounter>();
builder.Services.AddScoped<ClickFlusher>();
builder.Services.AddScoped<LinkService>();
builder.Services.AddHostedService<ClickFlushService>();

builder.Services.AddSnipRateLimiting(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<SnipDbContext>("postgres")
    .AddCheck<RedisHealthCheck>("redis", failureStatus: HealthStatus.Degraded);

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<SnipDbContext>().Database.MigrateAsync();
}

app.UseRequestTiming();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// The demo client in wwwroot (index.html) talks to the API from the same origin.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();

app.MapHealthChecks("/health");
app.MapLinkEndpoints();

app.Run();

// Lets WebApplicationFactory<Program> find the entry point in integration tests.
public partial class Program;
