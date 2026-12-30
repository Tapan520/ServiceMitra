using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IMessageControlRepository
{
    Task<(long OwnerUserId, bool OptedOut, bool Consent)?> GetSendStateAsync(long customerId, CancellationToken cancellationToken = default);

    /// <summary>Counts one message against the shop's month; false when the limit is reached.</summary>
    Task<bool> TryReserveAsync(long ownerUserId, string period, CancellationToken cancellationToken = default);
    Task ReleaseAsync(long ownerUserId, string period, CancellationToken cancellationToken = default);
    Task<ShopUsage> GetUsageAsync(long ownerUserId, string period, CancellationToken cancellationToken = default);
    Task SetMonthlyLimitAsync(long ownerUserId, int? limit, CancellationToken cancellationToken = default);

    Task<DeliverySummary> GetDeliverySummaryAsync(DeliveryQuery query, CancellationToken cancellationToken = default);
    Task<int> CountDeliveriesAsync(DeliveryQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DeliveryItem>> GetDeliveriesAsync(DeliveryQuery query, int skip, int take, CancellationToken cancellationToken = default);

    /// <summary>Marks a failed message as being resent, so it cannot be sent twice. Null when it cannot be resent.</summary>
    Task<ResendItem?> ClaimResendAsync(long id, long ownerUserId, CancellationToken cancellationToken = default);
    Task UndoResendClaimAsync(long id, CancellationToken cancellationToken = default);
    /// <summary>Stops the automatic retry of a greeting or scheduled message that has now been resent.</summary>
    Task CancelRetryAsync(long customerId, string channel, string source, CancellationToken cancellationToken = default);
}
