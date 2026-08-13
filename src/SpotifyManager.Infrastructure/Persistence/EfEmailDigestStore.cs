using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SpotifyManager.Application.Notifications;

namespace SpotifyManager.Infrastructure.Persistence;

internal sealed class EfEmailDigestStore(SpotifyManagerDbContext dbContext) : IEmailDigestStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DueEmailDigest?> GetDueAsync(
        Guid subscriptionId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var context = await dbContext.NotificationSubscriptions
            .AsNoTracking()
            .Where(subscription =>
                subscription.Id == subscriptionId &&
                subscription.Enabled &&
                subscription.NextDueAt <= now)
            .Join(
                dbContext.ForkedPlaylists.AsNoTracking(),
                subscription => subscription.ForkedPlaylistId,
                fork => fork.Id,
                (subscription, fork) => new { subscription, fork })
            .Join(
                dbContext.SourcePlaylists.AsNoTracking(),
                pair => pair.fork.SourcePlaylistId,
                source => source.Id,
                (pair, source) => new { pair.subscription, pair.fork, source })
            .Join(
                dbContext.Users.AsNoTracking(),
                context => context.subscription.UserId,
                user => user.Id,
                (context, user) => new
                {
                    SubscriptionId = context.subscription.Id,
                    context.subscription.UserId,
                    ForkId = context.subscription.ForkedPlaylistId,
                    ForkName = context.fork.Name,
                    SourceName = context.source.Name,
                    SourcePlaylistId = context.source.Id,
                    DeliveryEmail = user.Email,
                    context.subscription.IntervalKind,
                    context.subscription.IntervalConfigurationJson,
                    DueAt = context.subscription.NextDueAt,
                    Since = context.subscription.LastEvaluatedAt,
                })
            .SingleOrDefaultAsync(cancellationToken);
        if (context is null || context.DeliveryEmail.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var since = context.Since ?? DateTimeOffset.MinValue;
        var records = await dbContext.PlaylistChanges
            .AsNoTracking()
            .Where(change =>
                change.SourcePlaylistId == context.SourcePlaylistId &&
                change.CreatedAt > since &&
                change.CreatedAt <= now)
            .OrderBy(change => change.CreatedAt)
            .ThenBy(change => change.ToPosition ?? change.FromPosition)
            .ToArrayAsync(cancellationToken);
        var configuration = JsonSerializer.Deserialize<IntervalConfiguration>(
            context.IntervalConfigurationJson,
            JsonOptions);
        return new DueEmailDigest(
            context.SubscriptionId,
            context.UserId,
            context.ForkId,
            context.ForkName,
            context.SourceName,
            context.DeliveryEmail,
            Enum.Parse<DigestIntervalKind>(context.IntervalKind),
            configuration?.CustomIntervalDays,
            context.DueAt,
            records.Select(change =>
                {
                    var details = JsonSerializer.Deserialize<ChangeDetails>(change.DetailsJson, JsonOptions);
                    return new DigestChange(
                        change.Id,
                        change.Type,
                        details?.Title ?? "Unknown item",
                        details?.Artists ?? [],
                        change.FromPosition,
                        change.ToPosition,
                        change.CreatedAt);
                })
                .ToArray());
    }

    public async Task<bool> BeginDeliveryAsync(
        DueEmailDigest digest,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var log = await dbContext.EmailDigestLogs.SingleOrDefaultAsync(
            candidate => candidate.IdempotencyKey == idempotencyKey,
            cancellationToken);
        if (log?.Status == "Sent")
        {
            return false;
        }

        if (log is null)
        {
            dbContext.EmailDigestLogs.Add(new EmailDigestLogRecord
            {
                Id = Guid.NewGuid(),
                UserId = digest.UserId,
                IdempotencyKey = idempotencyKey,
                DueAt = digest.DueAt,
                IncludedChangeIds = digest.Changes.Select(change => change.Id).ToArray(),
            });
        }
        else
        {
            log.Status = "Pending";
            log.Error = null;
            log.IncludedChangeIds = digest.Changes.Select(change => change.Id).ToArray();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task CompleteAsync(
        DueEmailDigest digest,
        string idempotencyKey,
        DateTimeOffset evaluatedAt,
        DateTimeOffset nextDueAt,
        bool sent,
        CancellationToken cancellationToken)
    {
        var subscription = await dbContext.NotificationSubscriptions.SingleAsync(
            candidate => candidate.Id == digest.SubscriptionId,
            cancellationToken);
        subscription.LastEvaluatedAt = evaluatedAt;
        subscription.LastEvaluatedChangeId = digest.Changes.LastOrDefault()?.Id;
        subscription.NextDueAt = nextDueAt;
        if (sent)
        {
            subscription.LastSentAt = evaluatedAt;
            var log = await dbContext.EmailDigestLogs.SingleAsync(
                candidate => candidate.IdempotencyKey == idempotencyKey,
                cancellationToken);
            log.Status = "Sent";
            log.SentAt = evaluatedAt;
            log.Error = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkFailedAsync(
        string idempotencyKey,
        string error,
        CancellationToken cancellationToken)
    {
        var normalizedError = error.Length <= 2000 ? error : error[..2000];
        await dbContext.EmailDigestLogs
            .Where(log => log.IdempotencyKey == idempotencyKey)
            .ExecuteUpdateAsync(
                updates => updates
                    .SetProperty(log => log.Status, "Failed")
                    .SetProperty(log => log.Error, normalizedError),
                cancellationToken);
    }

    private sealed record IntervalConfiguration(int? CustomIntervalDays);
    private sealed record ChangeDetails(string Title, IReadOnlyList<string> Artists, string Availability);
}
