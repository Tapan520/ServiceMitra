using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IOrderRepository
{
    Task<IReadOnlyList<ServiceOrderListItem>> GetRecentAsync(int take = 100, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ServiceOrderListItem>> GetFilteredAsync(
        long? customerId,
        byte? stageNo,
        DateTime? fromDate,
        DateTime? toDate,
        int take = 200,
        CancellationToken cancellationToken = default);
    Task<ServiceOrderDetails?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<long> CreateAsync(
        long customerId,
        string? orderNumber,
        string serviceTitle,
        string? assetType,
        string? assetIdentifier,
        DateTime? scheduledDate,
        string? notes,
        CancellationToken cancellationToken = default);
    Task UpdateStageAsync(long orderId, byte stageNo, string? remarks, CancellationToken cancellationToken = default);
}
