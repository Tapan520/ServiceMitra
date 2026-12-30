using ServiceMitra.Models;

namespace ServiceMitra.Notifications;

public interface ICustomerMessageService
{
    Task<NotificationResult> SendAsync(Customer customer, string channel, string subject, string message, bool promotional, CancellationToken cancellationToken = default);
}
