using ServiceMitra.Models.Admin;

namespace ServiceMitra.Repositories;

public interface IAdminPanelRepository
{
    Task<IntegrationSettings> GetIntegrationSettingsAsync(CancellationToken cancellationToken = default);
    Task SaveIntegrationSettingsAsync(IntegrationSettings settings, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminUserOption>> GetAdminUsersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminUserOption>> GetShopOwnerUsersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShopItem>> GetShopsAsync(CancellationToken cancellationToken = default);
    Task<long> CreateShopAsync(string shopName, long adminUserId, long? shopOwnerUserId, CancellationToken cancellationToken = default);
    Task RenameShopAsync(long shopId, string shopName, CancellationToken cancellationToken = default);
    Task AssignShopAdminAsync(long shopId, long adminUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPerformanceItem>> GetAdminPerformanceAsync(CancellationToken cancellationToken = default);
}
