namespace SpotifyManager.Application.Notifications;

public enum DigestIntervalKind
{
    Daily = 1,
    Weekly = 2,
    Monthly = 3,
    Custom = 4,
}

public sealed record NotificationSubscriptionView(
    Guid Id,
    Guid ForkId,
    bool Enabled,
    DigestIntervalKind IntervalKind,
    int? CustomIntervalDays,
    string TimeZone,
    string DeliveryEmail,
    DateTimeOffset NextDueAt,
    DateTimeOffset? LastEvaluatedAt,
    DateTimeOffset? LastSentAt);

public sealed record SaveNotificationSubscriptionCommand(
    Guid ForkId,
    Guid UserId,
    bool Enabled,
    DigestIntervalKind IntervalKind,
    int? CustomIntervalDays,
    string TimeZone,
    string DeliveryEmail);

public interface INotificationSubscriptionStore
{
    Task<NotificationSubscriptionView?> GetAsync(
        Guid forkId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<NotificationSubscriptionView?> SaveAsync(
        SaveNotificationSubscriptionCommand command,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}

public static class DigestSchedule
{
    public static DateTimeOffset NextDueAt(
        DateTimeOffset from,
        DigestIntervalKind intervalKind,
        int? customIntervalDays) => intervalKind switch
        {
            DigestIntervalKind.Daily => from.AddDays(1),
            DigestIntervalKind.Weekly => from.AddDays(7),
            DigestIntervalKind.Monthly => from.AddMonths(1),
            DigestIntervalKind.Custom when customIntervalDays is >= 1 and <= 90 =>
                from.AddDays(customIntervalDays.Value),
            DigestIntervalKind.Custom => throw new ArgumentOutOfRangeException(
                nameof(customIntervalDays),
                "A custom digest interval must be between 1 and 90 days."),
            _ => throw new ArgumentOutOfRangeException(nameof(intervalKind), intervalKind, null),
        };
}
