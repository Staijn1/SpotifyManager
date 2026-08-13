using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SpotifyManager.Application.Notifications;

namespace SpotifyManager.Infrastructure.Notifications;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 1025;
    public bool UseTls { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "notifications@spotify-manager.local";
    public string FromName { get; set; } = "Spotify Manager";
}

internal sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var smtp = new SmtpClient(options.SmtpHost, options.SmtpPort)
        {
            EnableSsl = options.UseTls,
        };
        if (!string.IsNullOrWhiteSpace(options.Username))
        {
            smtp.Credentials = new NetworkCredential(options.Username, options.Password);
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromName),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true,
        };
        mail.To.Add(message.To);
        await smtp.SendMailAsync(mail).WaitAsync(cancellationToken);
    }
}
