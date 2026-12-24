using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using ServiceMitra.Repositories;

namespace ServiceMitra.Notifications;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly IAdminPanelRepository _adminPanelRepository;

    public SmtpEmailSender(IOptions<EmailOptions> options, IAdminPanelRepository adminPanelRepository)
    {
        _options = options.Value;
        _adminPanelRepository = adminPanelRepository;
    }

    public async Task<NotificationResult> SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        var dbSettings = await _adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);

        var fromEmail = string.IsNullOrWhiteSpace(dbSettings.EmailFromEmail) ? _options.FromEmail : dbSettings.EmailFromEmail;
        var fromName = string.IsNullOrWhiteSpace(dbSettings.EmailFromName) ? _options.FromName : dbSettings.EmailFromName;
        var smtpHost = string.IsNullOrWhiteSpace(dbSettings.EmailSmtpHost) ? _options.SmtpHost : dbSettings.EmailSmtpHost;
        var smtpPort = dbSettings.EmailSmtpPort.GetValueOrDefault(_options.SmtpPort);
        var smtpUser = string.IsNullOrWhiteSpace(dbSettings.EmailSmtpUser) ? _options.SmtpUser : dbSettings.EmailSmtpUser;
        var smtpPassword = string.IsNullOrWhiteSpace(dbSettings.EmailSmtpPassword) ? _options.SmtpPassword : dbSettings.EmailSmtpPassword;
        var useSsl = dbSettings.EmailUseSsl ?? _options.UseSsl;

        if (string.IsNullOrWhiteSpace(to))
        {
            return NotificationResult.Fail("Email address is missing.");
        }

        if (string.IsNullOrWhiteSpace(smtpHost) || string.IsNullOrWhiteSpace(fromEmail))
        {
            return NotificationResult.Fail("Email provider settings are not configured.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };

        message.To.Add(to);

        using var client = new SmtpClient(smtpHost, smtpPort)
        {
            EnableSsl = useSsl
        };

        if (!string.IsNullOrWhiteSpace(smtpUser))
        {
            client.Credentials = new NetworkCredential(smtpUser, smtpPassword);
        }

        using var registration = cancellationToken.Register(() => client.SendAsyncCancel());

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            return NotificationResult.Ok(Guid.NewGuid().ToString("N"));
        }
        catch (Exception ex)
        {
            return NotificationResult.Fail(ex.Message);
        }
    }
}
