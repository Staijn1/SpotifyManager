using System.Net.Mail;

namespace SpotifyManager.Application.Notifications;

public sealed class SaveNotificationSubscriptionHandler(
    INotificationSubscriptionStore store,
    TimeProvider timeProvider)
{
    public Task<NotificationSubscriptionView?> HandleAsync(
        SaveNotificationSubscriptionCommand command,
        CancellationToken cancellationToken)
    {
        Validate(command);
        return store.SaveAsync(command, timeProvider.GetUtcNow(), cancellationToken);
    }

    private static void Validate(SaveNotificationSubscriptionCommand command)
    {
        if (command.ForkId == Guid.Empty || command.UserId == Guid.Empty)
        {
            throw new ArgumentException("A fork and user are required.", nameof(command));
        }

        _ = DigestSchedule.NextDueAt(
            DateTimeOffset.UnixEpoch,
            command.IntervalKind,
            command.CustomIntervalDays);

        if (string.IsNullOrWhiteSpace(command.TimeZone) || command.TimeZone.Length > 100)
        {
            throw new ArgumentException("A valid time zone is required.", nameof(command));
        }

        try
        {
            var address = new MailAddress(command.DeliveryEmail);
            if (!string.Equals(address.Address, command.DeliveryEmail.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException();
            }
        }
        catch (FormatException)
        {
            throw new ArgumentException("A valid delivery email address is required.", nameof(command));
        }
    }
}
