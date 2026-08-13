using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using SpotifyManager.Application.Forks;
using SpotifyManager.Application.Changes;
using SpotifyManager.Application.Providers;
using SpotifyManager.Application.Notifications;
using SpotifyManager.Api;
using SpotifyManager.Infrastructure;
using SpotifyManager.Provider.Spotify;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.AddExceptionHandler<ProviderExceptionHandler>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedHost |
        ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddHealthChecks()
    .AddCheck<PostgresReadinessHealthCheck>("postgres", tags: ["ready"]);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IProviderStrategyResolver, ProviderStrategyResolver>();
builder.Services.AddScoped<ForkPlaylistHandler>();
builder.Services.AddScoped<RefreshForkChangesHandler>();
builder.Services.AddScoped<SaveNotificationSubscriptionHandler>();
builder.Services.AddSpotifyManagerInfrastructure(builder.Configuration);
builder.Services.AddSpotifyProvider(builder.Configuration);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
});

var api = app.MapGroup("/api/v1");
api.MapSpotifyAuthorizationEndpoints();
api.MapPlaylistEndpoints();
api.MapChangeReviewEndpoints();
api.MapNotificationEndpoints();
api.MapGet("/system/status", () => Results.Ok(new
{
    service = "Spotify Manager API",
    architecture = "modular-monolith",
    provider = "Spotify",
    database = "PostgreSQL",
    utcNow = DateTimeOffset.UtcNow,
}));

app.Run();

public partial class Program;
