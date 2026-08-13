using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SpotifyManager.Application.Notifications;

namespace SpotifyManager.Infrastructure.Persistence;

internal sealed class EfNotificationSubscriptionStore(SpotifyManagerDbContext dbContext)
    : INotificationSubscriptionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<NotificationSubscriptionView?> GetAsync(
        Guid forkId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var record = await dbContext.NotificationSubscriptions
            .AsNoTracking()
            .Where(subscription =>
                subscription.ForkedPlaylistId == forkId &&
                subscription.UserId == userId)
            .Join(
                dbContext.Users.AsNoTracking(),
                subscription => subscription.UserId,
                user => user.Id,
                (subscription, user) => new { Subscription = subscription, user.Email })
            .SingleOrDefaultAsync(cancellationToken);
        return record is null
            ? null
            : ToView(record.Subscription, record.Email);
    }

    public async Task<NotificationSubscriptionView?> SaveAsync(
        SaveNotificationSubscriptionCommand command,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var fork = await dbContext.ForkedPlaylists
            .Include(candidate => candidate.User)
            .SingleOrDefaultAsync(
                candidate => candidate.Id == command.ForkId && candidate.UserId == command.UserId,
                cancellationToken);
        if (fork is null)
        {
            return null;
        }

        var deliveryEmail = command.DeliveryEmail.Trim().ToLowerInvariant();
        if (!string.Equals(fork.User.Email, deliveryEmail, StringComparison.OrdinalIgnoreCase))
        {
            fork.User.Email = deliveryEmail;
            fork.User.EmailVerified = false;
            fork.User.UpdatedAt = now;
        }

        var subscription = await dbContext.NotificationSubscriptions.SingleOrDefaultAsync(
            candidate => candidate.ForkedPlaylistId == command.ForkId,
            cancellationToken);
        var nextDueAt = DigestSchedule.NextDueAt(
            now,
            command.IntervalKind,
            command.CustomIntervalDays);
        if (subscription is null)
        {
            subscription = new NotificationSubscriptionRecord
            {
                Id = Guid.NewGuid(),
                UserId = command.UserId,
                ForkedPlaylistId = command.ForkId,
                LastEvaluatedAt = now,
            };
            dbContext.NotificationSubscriptions.Add(subscription);
        }

        subscription.Enabled = command.Enabled;
        subscription.IntervalKind = command.IntervalKind.ToString();
        subscription.IntervalConfigurationJson = JsonSerializer.Serialize(
            new IntervalConfiguration(command.CustomIntervalDays),
            JsonOptions);
        subscription.TimeZone = command.TimeZone.Trim();
        subscription.NextDueAt = nextDueAt;

        var scheduledWork = await dbContext.ScheduledWork
            .SingleOrDefaultAsync(
                work =>
                    work.WorkType == "EmailDigest" &&
                    work.TargetId == subscription.Id &&
                    work.Status != "Completed",
                cancellationToken);
        if (command.Enabled)
        {
            if (scheduledWork is null)
            {
                dbContext.ScheduledWork.Add(new ScheduledWorkRecord
                {
                    Id = Guid.NewGuid(),
                    WorkType = "EmailDigest",
                    TargetId = subscription.Id,
                    DueAt = nextDueAt,
                    Status = "Pending",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
            else
            {
                scheduledWork.DueAt = nextDueAt;
                scheduledWork.Status = "Pending";
                scheduledWork.AttemptCount = 0;
                scheduledWork.LeaseOwner = null;
                scheduledWork.LeaseExpiresAt = null;
                scheduledWork.LastError = null;
                scheduledWork.UpdatedAt = now;
            }
        }
        else if (scheduledWork is not null)
        {
            scheduledWork.Status = "Completed";
            scheduledWork.LeaseOwner = null;
            scheduledWork.LeaseExpiresAt = null;
            scheduledWork.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(subscription, deliveryEmail);
    }

    private static NotificationSubscriptionView ToView(
        NotificationSubscriptionRecord subscription,
        string email)
    {
        var configuration = JsonSerializer.Deserialize<IntervalConfiguration>(
            subscription.IntervalConfigurationJson,
            JsonOptions);
        return new NotificationSubscriptionView(
            subscription.Id,
            subscription.ForkedPlaylistId,
            subscription.Enabled,
            Enum.Parse<DigestIntervalKind>(subscription.IntervalKind),
            configuration?.CustomIntervalDays,
            subscription.TimeZone,
            email,
            subscription.NextDueAt,
            subscription.LastEvaluatedAt,
            subscription.LastSentAt);
    }

    private sealed record IntervalConfiguration(int? CustomIntervalDays);
}
