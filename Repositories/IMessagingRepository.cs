using ServiceMitra.Models;
using ServiceMitra.Notifications;

namespace ServiceMitra.Repositories;

public interface IMessagingRepository
{
    Task<IReadOnlyList<MessageTemplate>> GetTemplatesAsync(long ownerUserId, CancellationToken cancellationToken = default);
    Task<MessageTemplate?> GetTemplateAsync(long id, CancellationToken cancellationToken = default);
    Task SaveTemplateAsync(MessageTemplate template, long? userId, CancellationToken cancellationToken = default);
    Task SetTemplateStatusAsync(long id, string status, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShopOccasionSetting>> GetSettingsAsync(long ownerUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShopOccasionSetting>> GetEnabledOccasionSettingsAsync(CancellationToken cancellationToken = default);
    /// <summary>The shop's chosen template for "service" or "bill".</summary>
    Task<ShopOccasionSetting?> GetShopSettingAsync(long ownerUserId, string occasionType, CancellationToken cancellationToken = default);

    /// <summary>Adds a sent or failed message to the message log, so delivery status can be tracked.</summary>
    Task LogOutboundAsync(long customerId, string channel, string destination, string messageBody, NotificationResult result, MessageMeta meta, CancellationToken cancellationToken = default);
    Task SaveSettingAsync(ShopOccasionSetting setting, CancellationToken cancellationToken = default);
    Task DeleteSettingAsync(long ownerUserId, string occasionType, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SpecialOccasion>> GetSpecialOccasionsAsync(long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task AddSpecialOccasionAsync(SpecialOccasion occasion, CancellationToken cancellationToken = default);
    Task DeleteSpecialOccasionAsync(long id, long ownerUserId, CancellationToken cancellationToken = default);

    Task<string?> GetShopNameAsync(long ownerUserId, CancellationToken cancellationToken = default);

    /// <summary>Reserves one send so that the same greeting is not sent twice.</summary>
    Task<bool> TryClaimOccasionAsync(long customerId, string occasionKey, int year, string channel, CancellationToken cancellationToken = default);
    Task CompleteOccasionAsync(long customerId, string occasionKey, int year, string channel, string destination, string messageBody, NotificationResult result, MessageMeta meta, CancellationToken cancellationToken = default);
}
