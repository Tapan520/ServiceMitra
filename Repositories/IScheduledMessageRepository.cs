using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IScheduledMessageRepository
{
    Task<int> CreateAsync(
        string title,
        string channel,
        string? subject,
        string messageBody,
        long templateId,
        string? offerText,
        string frequency,
        DateTime startRunUtc,
        DateTime? endUtc,
        IReadOnlyList<long> customerIds,
        long? ownerUserId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduledMessageListItem>> GetRecentAsync(int take = 200, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ScheduledMessageDueItem>> GetDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default);
    Task<bool> PauseAsync(long scheduleId, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<bool> ResumeAsync(long scheduleId, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(long scheduleId, long? ownerUserId = null, CancellationToken cancellationToken = default);
    /// <summary>Not allowed to send (consent or limit): no retry; a repeating schedule waits for its next date.</summary>
    Task MarkBlockedAsync(ScheduledMessageDueItem item, string destination, string error, CancellationToken cancellationToken = default);
    Task MarkSentAsync(ScheduledMessageDueItem item, string destination, string? providerMessageId, CancellationToken cancellationToken = default);
    Task MarkFailedAsync(long scheduleId, long customerId, string channel, string destination, string messageBody, string error, CancellationToken cancellationToken = default);
}
