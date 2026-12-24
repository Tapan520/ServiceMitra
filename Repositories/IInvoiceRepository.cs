using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public interface IInvoiceRepository
{
    Task<IReadOnlyList<InvoiceListItem>> GetRecentAsync(int take = 50, long? ownerUserId = null, CancellationToken cancellationToken = default);
    Task<long> CreateAsync(
        long customerId,
        string? billNumber,
        decimal amount,
        DateTime serviceDate,
        DateTime? nextServiceDate,
        string? notes,
        int reminderDaysBefore,
        string reminderChannel,
        long? ownerUserId = null,
        CancellationToken cancellationToken = default);
}
