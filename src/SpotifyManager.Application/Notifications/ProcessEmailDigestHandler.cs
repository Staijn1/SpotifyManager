using System.Net;
using System.Text;
using SpotifyManager.Domain.Playlists;

namespace SpotifyManager.Application.Notifications;

public sealed record DigestChange(
    Guid Id,
    PlaylistChangeType Type,
    string Title,
    IReadOnlyList<string> Artists,
    int? FromPosition,
    int? ToPosition,
    DateTimeOffset CreatedAt);

public sealed record DueEmailDigest(
    Guid SubscriptionId,
    Guid UserId,
    Guid ForkId,
    string ForkName,
    string SourceName,
    string DeliveryEmail,
    DigestIntervalKind IntervalKind,
    int? CustomIntervalDays,
    DateTimeOffset DueAt,
    IReadOnlyList<DigestChange> Changes);

public sealed record DigestProcessingResult(
    Guid SubscriptionId,
    bool Sent,
    int ChangeCount,
    DateTimeOffset NextDueAt);

public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public interface IEmailDigestStore
{
    Task<DueEmailDigest?> GetDueAsync(
        Guid subscriptionId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<bool> BeginDeliveryAsync(
        DueEmailDigest digest,
        string idempotencyKey,
        CancellationToken cancellationToken);

    Task CompleteAsync(
        DueEmailDigest digest,
        string idempotencyKey,
        DateTimeOffset evaluatedAt,
        DateTimeOffset nextDueAt,
        bool sent,
        CancellationToken cancellationToken);

    Task MarkFailedAsync(
        string idempotencyKey,
        string error,
        CancellationToken cancellationToken);
}

public sealed class ProcessEmailDigestHandler(
    IEmailDigestStore store,
    IEmailSender emailSender,
    TimeProvider timeProvider)
{
    public async Task<DigestProcessingResult?> HandleAsync(
        Guid subscriptionId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var digest = await store.GetDueAsync(subscriptionId, now, cancellationToken);
        if (digest is null)
        {
            return null;
        }

        var nextDueAt = DigestSchedule.NextDueAt(
            now,
            digest.IntervalKind,
            digest.CustomIntervalDays);
        if (digest.Changes.Count == 0)
        {
            await store.CompleteAsync(
                digest,
                IdempotencyKey(digest),
                now,
                nextDueAt,
                sent: false,
                cancellationToken);
            return new DigestProcessingResult(digest.SubscriptionId, false, 0, nextDueAt);
        }

        var idempotencyKey = IdempotencyKey(digest);
        var shouldSend = await store.BeginDeliveryAsync(digest, idempotencyKey, cancellationToken);
        if (!shouldSend)
        {
            await store.CompleteAsync(
                digest,
                idempotencyKey,
                now,
                nextDueAt,
                sent: false,
                cancellationToken);
            return new DigestProcessingResult(digest.SubscriptionId, false, 0, nextDueAt);
        }
        try
        {
            await emailSender.SendAsync(CreateMessage(digest), cancellationToken);
            await store.CompleteAsync(
                digest,
                idempotencyKey,
                now,
                nextDueAt,
                sent: true,
                cancellationToken);
            return new DigestProcessingResult(
                digest.SubscriptionId,
                true,
                digest.Changes.Count,
                nextDueAt);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await store.MarkFailedAsync(idempotencyKey, exception.Message, cancellationToken);
            throw;
        }
    }

    private static string IdempotencyKey(DueEmailDigest digest) =>
        $"digest:{digest.SubscriptionId:N}:{digest.DueAt:O}";

    private static EmailMessage CreateMessage(DueEmailDigest digest)
    {
        var body = new StringBuilder()
            .Append("<h1>Source changes for ")
            .Append(WebUtility.HtmlEncode(digest.ForkName))
            .Append("</h1><p>The original playlist <strong>")
            .Append(WebUtility.HtmlEncode(digest.SourceName))
            .Append("</strong> changed. Your remix was not modified.</p><ul>");

        foreach (var change in digest.Changes)
        {
            body.Append("<li><strong>")
                .Append(WebUtility.HtmlEncode(change.Type.ToString()))
                .Append(":</strong> ")
                .Append(WebUtility.HtmlEncode(change.Title));
            if (change.Artists.Count > 0)
            {
                body.Append(" — ")
                    .Append(WebUtility.HtmlEncode(string.Join(", ", change.Artists)));
            }
            body.Append("</li>");
        }

        body.Append("</ul><p>Open Spotify Manager to review these proposals.</p>");
        return new EmailMessage(
            digest.DeliveryEmail,
            $"{digest.Changes.Count} source change{(digest.Changes.Count == 1 ? string.Empty : "s")} for {digest.ForkName}",
            body.ToString());
    }
}
