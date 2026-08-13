using SpotifyManager.Application.Notifications;
using SpotifyManager.Domain.Playlists;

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

    [Fact]
    public async Task Digest_handler_does_not_send_when_no_source_changes_exist()
    {
        var store = new FakeDigestStore(CreateDigest([]));
        var sender = new FakeEmailSender();
        var handler = new ProcessEmailDigestHandler(store, sender, new FixedTimeProvider());

        var result = await handler.HandleAsync(store.Digest.SubscriptionId, CancellationToken.None);

        Assert.NotNull(result);
        Assert.False(result.Sent);
        Assert.Null(sender.Message);
        Assert.True(store.Completed);
    }

    [Fact]
    public async Task Digest_handler_sends_reviewable_changes_without_claiming_the_fork_was_modified()
    {
        var store = new FakeDigestStore(CreateDigest([
            new DigestChange(
                Guid.NewGuid(),
                PlaylistChangeType.Added,
                "Track <one>",
                ["Artist"],
                null,
                0,
                DateTimeOffset.Parse("2026-08-13T09:00:00Z")),
        ]));
        var sender = new FakeEmailSender();
        var handler = new ProcessEmailDigestHandler(store, sender, new FixedTimeProvider());

        var result = await handler.HandleAsync(store.Digest.SubscriptionId, CancellationToken.None);

        Assert.NotNull(result);
        Assert.True(result.Sent);
        Assert.NotNull(sender.Message);
        Assert.Contains("was not modified", sender.Message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Track &lt;one&gt;", sender.Message.HtmlBody, StringComparison.Ordinal);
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

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.Parse("2026-08-13T10:00:00Z");
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public EmailMessage? Message { get; private set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Message = message;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDigestStore(DueEmailDigest digest) : IEmailDigestStore
    {
        public DueEmailDigest Digest { get; } = digest;
        public bool Completed { get; private set; }

        public Task<DueEmailDigest?> GetDueAsync(
            Guid subscriptionId,
            DateTimeOffset now,
            CancellationToken cancellationToken) => Task.FromResult<DueEmailDigest?>(Digest);

        public Task<bool> BeginDeliveryAsync(
            DueEmailDigest digest,
            string idempotencyKey,
            CancellationToken cancellationToken) => Task.FromResult(true);

        public Task CompleteAsync(
            DueEmailDigest digest,
            string idempotencyKey,
            DateTimeOffset evaluatedAt,
            DateTimeOffset nextDueAt,
            bool sent,
            CancellationToken cancellationToken)
        {
            Completed = true;
            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(
            string idempotencyKey,
            string error,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private static DueEmailDigest CreateDigest(IReadOnlyList<DigestChange> changes) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Remix - Source",
            "Source",
            "listener@example.test",
            DigestIntervalKind.Weekly,
            null,
            DateTimeOffset.Parse("2026-08-13T10:00:00Z"),
            changes);
}
