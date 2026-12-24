using Microsoft.EntityFrameworkCore;
using Snip.Api.Data;
using Snip.Api.Links;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<SnipDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IShortCodeGenerator>(new ShortCodeGenerator());
builder.Services.AddScoped<ILinkRepository, EfLinkRepository>();
builder.Services.AddScoped<LinkService>();

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks().AddDbContextCheck<SnipDbContext>("postgres");

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<SnipDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapHealthChecks("/health");
app.MapLinkEndpoints();

app.Run();

// Lets WebApplicationFactory<Program> find the entry point in integration tests.
public partial class Program;
