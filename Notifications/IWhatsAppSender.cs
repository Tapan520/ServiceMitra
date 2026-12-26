namespace ServiceMitra.Notifications;

public interface IWhatsAppSender
{
    /// <summary>Free text. Meta delivers it only within 24 hours of the customer's last message.</summary>
    Task<NotificationResult> SendAsync(string to, string message, CancellationToken cancellationToken = default);

    /// <summary>Approved template message, usable at any time.</summary>
    Task<NotificationResult> SendTemplateAsync(string to, string templateName, string languageCode, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default);
}
