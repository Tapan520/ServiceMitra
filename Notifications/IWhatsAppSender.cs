namespace ServiceMitra.Notifications;

public interface IWhatsAppSender
{
    Task<NotificationResult> SendAsync(string to, string message, CancellationToken cancellationToken = default);
}
