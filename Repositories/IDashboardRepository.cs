using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IDashboardRepository
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
}
