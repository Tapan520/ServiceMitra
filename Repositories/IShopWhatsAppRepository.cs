using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IShopWhatsAppRepository
{
    /// <summary>Shop owners an admin may manage; pass null for all (SuperAdmin).</summary>
    Task<IReadOnlyList<ShopRef>> GetShopsAsync(long? adminUserId, CancellationToken cancellationToken = default);
    Task<ShopWhatsAppAccount?> GetAsync(long ownerUserId, CancellationToken cancellationToken = default);
    Task<ShopWhatsAppAccount?> GetByPhoneNumberIdAsync(string phoneNumberId, CancellationToken cancellationToken = default);
    Task<ShopWhatsAppAccount?> GetByWebhookKeyAsync(string webhookKey, CancellationToken cancellationToken = default);
    Task<bool> IsUsedByAnotherShopAsync(long ownerUserId, string phoneNumberId, string businessAccountId, CancellationToken cancellationToken = default);
    Task SaveAsync(ShopWhatsAppAccount account, long? updatedByUserId, CancellationToken cancellationToken = default);
}
