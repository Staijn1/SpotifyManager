using SpotifyManager.Application.Notifications;

namespace SpotifyManager.Architecture.Tests;

public sealed class NotificationSubscriptionTests
{
    [Theory]
    [InlineData(DigestIntervalKind.Daily, null, 1)]
    [InlineData(DigestIntervalKind.Weekly, null, 7)]
    [InlineData(DigestIntervalKind.Custom, 14, 14)]
    public void NextDueAt_uses_the_selected_interval(
        DigestIntervalKind interval,
        int? customDays,
        int expectedDays)
    {
        var now = DateTimeOffset.Parse("2026-08-13T10:00:00Z");

        var result = DigestSchedule.NextDueAt(now, interval, customDays);

        Assert.Equal(now.AddDays(expectedDays), result);
    }

    [Fact]
    public async Task Save_handler_rejects_an_invalid_delivery_address()
    {
        var handler = new SaveNotificationSubscriptionHandler(
            new FakeStore(),
            TimeProvider.System);

        await Assert.ThrowsAsync<ArgumentException>(() => handler.HandleAsync(
            new SaveNotificationSubscriptionCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                true,
                DigestIntervalKind.Weekly,
                null,
                "UTC",
                "not-an-email"),
            CancellationToken.None));
    }

    private sealed class FakeStore : INotificationSubscriptionStore
    {
        public Task<NotificationSubscriptionView?> GetAsync(
            Guid forkId,
            Guid userId,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<NotificationSubscriptionView?> SaveAsync(
            SaveNotificationSubscriptionCommand command,
            DateTimeOffset now,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
