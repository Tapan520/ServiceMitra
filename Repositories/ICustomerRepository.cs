using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface ICustomerRepository
{
    Task<IReadOnlyList<Customer>> GetAllAsync(long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<Customer?> GetByIdAsync(long id, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<long> CreateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task UpdateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default);
    /// <summary>Records or withdraws consent to offers, with a history entry for each customer changed.</summary>
    Task<int> SetConsentAsync(IReadOnlyCollection<long> customerIds, bool consented, string source, long? changedByUserId, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<(int Bills, int Orders, int Messages)> CountRecordsAsync(long customerId, CancellationToken cancellationToken = default);
    /// <summary>Deletes the customer and everything recorded about them.</summary>
    Task<bool> DeleteAsync(long customerId, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<int> OptOutWhatsAppAsync(long ownerUserId, string fromNumber, CancellationToken cancellationToken = default);
}
