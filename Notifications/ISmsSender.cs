namespace ServiceMitra.Notifications;

public interface ISmsSender
{
    Task<NotificationResult> SendAsync(string to, string message, CancellationToken cancellationToken = default);
}
