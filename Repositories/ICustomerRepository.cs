using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface ICustomerRepository
{
    Task<IReadOnlyList<Customer>> GetAllAsync(long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<Customer?> GetByIdAsync(long id, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<long> CreateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task UpdateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<int> DeleteAsync(long id, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<int> OptOutWhatsAppAsync(long ownerUserId, string fromNumber, CancellationToken cancellationToken = default);
}
