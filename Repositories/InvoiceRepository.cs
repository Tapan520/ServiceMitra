using ServiceMitra.Data;
using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public sealed class InvoiceRepository : IInvoiceRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public InvoiceRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<InvoiceListItem>> GetRecentAsync(int take = 50, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
SELECT i.id, i.customer_id, c.full_name AS customer_name, i.bill_number, i.amount, i.service_date, i.next_service_date, i.notes
FROM service_invoices i
INNER JOIN customers c ON c.id = i.customer_id
";

        if (ownerUserId.HasValue)
        {
            sql += "WHERE c.owner_user_id = @ownerUserId\n";
        }

        sql += "ORDER BY i.id DESC\nLIMIT @take;";

        var result = new List<InvoiceListItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        if (ownerUserId.HasValue)
        {
            cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
        }
        cmd.Parameters.AddWithValue("@take", take);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var billNumberOrdinal = reader.GetOrdinal("bill_number");
            var nextServiceDateOrdinal = reader.GetOrdinal("next_service_date");
            var notesOrdinal = reader.GetOrdinal("notes");

            result.Add(new InvoiceListItem
            {
                Id = reader.GetInt64("id"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("customer_name"),
                BillNumber = reader.IsDBNull(billNumberOrdinal) ? null : reader.GetString(billNumberOrdinal),
                Amount = reader.GetDecimal("amount"),
                ServiceDate = reader.GetDateTime("service_date"),
                NextServiceDate = reader.IsDBNull(nextServiceDateOrdinal) ? null : reader.GetDateTime(nextServiceDateOrdinal),
                Notes = reader.IsDBNull(notesOrdinal) ? null : reader.GetString(notesOrdinal)
            });
        }

        return result;
    }

    public async Task<long> CreateAsync(
        long customerId,
        string? billNumber,
        decimal amount,
        DateTime serviceDate,
        DateTime? nextServiceDate,
        string? notes,
        int reminderDaysBefore,
        string reminderChannel,
        long? ownerUserId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (ownerUserId.HasValue)
        {
            const string validateCustomerSql = @"
SELECT COUNT(1)
FROM customers
WHERE id = @customerId
  AND owner_user_id = @ownerUserId;";

            await using var validateCustomerCmd = connection.CreateCommand();
            validateCustomerCmd.Transaction = transaction;
            validateCustomerCmd.CommandText = validateCustomerSql;
            validateCustomerCmd.Parameters.AddWithValue("@customerId", customerId);
            validateCustomerCmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
            var validCount = Convert.ToInt32(await validateCustomerCmd.ExecuteScalarAsync(cancellationToken));
            if (validCount == 0)
            {
                throw new InvalidOperationException("Customer does not belong to current shop owner.");
            }
        }

        const string invoiceSql = @"
INSERT INTO service_invoices (customer_id, bill_number, amount, service_date, next_service_date, notes)
VALUES (@customerId, @billNumber, @amount, @serviceDate, @nextServiceDate, @notes);
SELECT LAST_INSERT_ID();";

        await using var invoiceCmd = connection.CreateCommand();
        invoiceCmd.Transaction = transaction;
        invoiceCmd.CommandText = invoiceSql;
        invoiceCmd.Parameters.AddWithValue("@customerId", customerId);
        invoiceCmd.Parameters.AddWithValue("@billNumber", billNumber);
        invoiceCmd.Parameters.AddWithValue("@amount", amount);
        invoiceCmd.Parameters.AddWithValue("@serviceDate", serviceDate.Date);
        invoiceCmd.Parameters.AddWithValue("@nextServiceDate", nextServiceDate?.Date);
        invoiceCmd.Parameters.AddWithValue("@notes", notes);

        var invoiceIdValue = await invoiceCmd.ExecuteScalarAsync(cancellationToken);
        var invoiceId = Convert.ToInt64(invoiceIdValue);

        if (nextServiceDate.HasValue)
        {
            var scheduleDateUtc = DateTime.SpecifyKind(nextServiceDate.Value.Date.AddDays(-Math.Max(reminderDaysBefore, 0)), DateTimeKind.Utc);

            const string scheduleSql = @"
INSERT INTO reminder_schedules (invoice_id, customer_id, channel, template_key, scheduled_for_utc, status)
VALUES (@invoiceId, @customerId, @channel, @templateKey, @scheduledForUtc, @status);";

            await using var scheduleCmd = connection.CreateCommand();
            scheduleCmd.Transaction = transaction;
            scheduleCmd.CommandText = scheduleSql;
            scheduleCmd.Parameters.AddWithValue("@invoiceId", invoiceId);
            scheduleCmd.Parameters.AddWithValue("@customerId", customerId);
            scheduleCmd.Parameters.AddWithValue("@channel", reminderChannel.ToLowerInvariant());
            scheduleCmd.Parameters.AddWithValue("@templateKey", "next-service");
            scheduleCmd.Parameters.AddWithValue("@scheduledForUtc", scheduleDateUtc);
            scheduleCmd.Parameters.AddWithValue("@status", "pending");

            await scheduleCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return invoiceId;
    }
}
