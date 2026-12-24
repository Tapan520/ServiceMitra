using ServiceMitra.Models.Admin;

namespace ServiceMitra.Repositories;

public interface IAdminRepository
{
    Task<IReadOnlyList<RoleItem>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<long> CreateRoleAsync(string roleName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserAdminListItem>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<long> CreateUserAsync(
        long? providerId,
        string fullName,
        string email,
        string password,
        long roleId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(CancellationToken cancellationToken = default);
    Task<long> CreateProviderAsync(
        string businessName,
        string? contactPerson,
        string? phoneNumber,
        string? email,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SubscriptionAdminListItem>> GetSubscriptionsAsync(CancellationToken cancellationToken = default);
    Task<long> CreateSubscriptionAsync(
        long providerId,
        string planName,
        DateTime startDate,
        DateTime endDate,
        string status,
        decimal amount,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentAdminListItem>> GetPaymentsAsync(CancellationToken cancellationToken = default);
    Task<long> CreatePaymentAsync(
        long providerId,
        long? subscriptionId,
        decimal amount,
        string currency,
        DateTime paymentDate,
        string? method,
        string? referenceNo,
        string status,
        string? notes,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProviderActivationItem>> GetProviderActivationsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserActivationItem>> GetUserActivationsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SubscriptionAdminListItem>> GetSubscriptionActivationsAsync(CancellationToken cancellationToken = default);

    Task SetProviderActiveAsync(long providerId, bool isActive, string? remarks, CancellationToken cancellationToken = default);
    Task SetUserActiveAsync(long userId, bool isActive, string? remarks, CancellationToken cancellationToken = default);
    Task SetSubscriptionStatusAsync(long subscriptionId, string status, string? remarks, CancellationToken cancellationToken = default);
}
