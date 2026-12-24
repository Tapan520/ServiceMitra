namespace ServiceMitra.Notifications;

public interface IEmailSender
{
    Task<NotificationResult> SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}
