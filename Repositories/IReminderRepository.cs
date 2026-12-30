using ServiceMitra.Models;
using ServiceMitra.Models.Admin;

namespace ServiceMitra.Repositories;

public interface IReminderRepository
{
    Task<IReadOnlyList<ReminderDueItem>> GetDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default);
    Task MarkSentAsync(long scheduleId, long customerId, string channel, string destination, string messageBody, string? providerMessageId, MessageMeta meta, CancellationToken cancellationToken = default);
    Task MarkFailedAsync(long scheduleId, long customerId, string channel, string destination, string messageBody, string error, MessageMeta meta, CancellationToken cancellationToken = default);
    Task<bool> UpdateOutboundStatusByProviderMessageIdAsync(long ownerUserId, string providerMessageId, string status, string? error, DateTime? webhookUtc, CancellationToken cancellationToken = default);
    Task<int> SaveInboundWhatsAppMessagesAsync(long ownerUserId, IReadOnlyList<InboundWhatsAppMessage> messages, string rawPayload, CancellationToken cancellationToken = default);
    Task<int> CountWebhookDeliveryLogsAsync(WebhookDeliveryLogQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WebhookDeliveryLogItem>> GetWebhookDeliveryLogsAsync(WebhookDeliveryLogQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WebhookDeliveryLogItem>> GetWebhookDeliveryLogsForExportAsync(WebhookDeliveryLogQuery query, CancellationToken cancellationToken = default);
}
