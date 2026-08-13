using SpotifyManager.Application.Connections;
using SpotifyManager.Application.Notifications;

namespace SpotifyManager.Api;

internal static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/forks/{forkId:guid}/notification-subscription", GetAsync);
        endpoints.MapPut("/forks/{forkId:guid}/notification-subscription", SaveAsync);
        return endpoints;
    }

    private sealed record SaveSubscriptionRequest(
        bool Enabled,
        string? IntervalKind,
        int? CustomIntervalDays,
        string? TimeZone,
        string? DeliveryEmail);

    private static async Task<IResult> GetAsync(
        HttpContext context,
        Guid forkId,
        IProviderConnectionStore connectionStore,
        INotificationSubscriptionStore subscriptionStore,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var session = await SpotifyAuthorizationEndpoints.GetAuthenticatedSessionAsync(
            context,
            connectionStore,
            timeProvider,
            cancellationToken);
        if (session is null)
        {
            return Results.Unauthorized();
        }

        var subscription = await subscriptionStore.GetAsync(
            forkId,
            session.UserId,
            cancellationToken);
        return subscription is null
            ? Results.Ok(new
            {
                id = (Guid?)null,
                forkId,
                enabled = false,
                intervalKind = "weekly",
                customIntervalDays = (int?)null,
                timeZone = "UTC",
                deliveryEmail = session.Email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)
                    ? string.Empty
                    : session.Email,
                nextDueAt = (DateTimeOffset?)null,
                lastEvaluatedAt = (DateTimeOffset?)null,
                lastSentAt = (DateTimeOffset?)null,
            })
            : Results.Ok(ToResponse(subscription));
    }

    private static async Task<IResult> SaveAsync(
        HttpContext context,
        Guid forkId,
        SaveSubscriptionRequest request,
        IProviderConnectionStore connectionStore,
        SaveNotificationSubscriptionHandler handler,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var session = await SpotifyAuthorizationEndpoints.GetAuthenticatedSessionAsync(
            context,
            connectionStore,
            timeProvider,
            cancellationToken);
        if (session is null)
        {
            return Results.Unauthorized();
        }

        if (!Enum.TryParse<DigestIntervalKind>(request.IntervalKind, true, out var intervalKind))
        {
            return Validation("intervalKind", "Choose daily, weekly, monthly, or custom.");
        }

        try
        {
            var subscription = await handler.HandleAsync(
                new SaveNotificationSubscriptionCommand(
                    forkId,
                    session.UserId,
                    request.Enabled,
                    intervalKind,
                    request.CustomIntervalDays,
                    request.TimeZone ?? string.Empty,
                    request.DeliveryEmail ?? string.Empty),
                cancellationToken);
            return subscription is null
                ? Results.NotFound()
                : Results.Ok(ToResponse(subscription));
        }
        catch (ArgumentException exception)
        {
            return Validation("subscription", exception.Message);
        }
    }

    private static object ToResponse(NotificationSubscriptionView subscription) => new
    {
        subscription.Id,
        subscription.ForkId,
        subscription.Enabled,
        intervalKind = subscription.IntervalKind.ToString().ToLowerInvariant(),
        subscription.CustomIntervalDays,
        subscription.TimeZone,
        subscription.DeliveryEmail,
        subscription.NextDueAt,
        subscription.LastEvaluatedAt,
        subscription.LastSentAt,
    };

    private static IResult Validation(string key, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [key] = [message],
        });
}
