using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IDashboardRepository
{
    Task<DashboardSummary> GetSummaryAsync(long? ownerUserId, CancellationToken cancellationToken = default);
}
