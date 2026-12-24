using ServiceMitra.Data;
using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public sealed class DashboardRepository : IDashboardRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public DashboardRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT
  (SELECT COUNT(*) FROM customers) AS total_customers,
  (SELECT COUNT(*) FROM service_invoices) AS total_invoices,
  (SELECT COUNT(*) FROM reminder_schedules WHERE status = 'pending') AS pending_reminders,
  (SELECT COUNT(*) FROM reminder_schedules WHERE status = 'sent') AS sent_reminders,
  (SELECT COUNT(*) FROM reminder_schedules WHERE status = 'failed') AS failed_reminders;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new DashboardSummary();
        }

        return new DashboardSummary
        {
            TotalCustomers = reader.GetInt32("total_customers"),
            TotalInvoices = reader.GetInt32("total_invoices"),
            PendingReminders = reader.GetInt32("pending_reminders"),
            SentReminders = reader.GetInt32("sent_reminders"),
            FailedReminders = reader.GetInt32("failed_reminders")
        };
    }
}
