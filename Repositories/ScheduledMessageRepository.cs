using ServiceMitra.Data;
using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public sealed class ScheduledMessageRepository : IScheduledMessageRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public ScheduledMessageRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<int> CreateAsync(
        string title,
        string channel,
        string? subject,
        string messageBody,
        long templateId,
        string? offerText,
        string frequency,
        DateTime startRunUtc,
        DateTime? endUtc,
        IReadOnlyList<long> customerIds,
        long? ownerUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (customerIds.Count == 0)
        {
            return 0;
        }

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        var sql = @"
INSERT INTO scheduled_messages
(customer_id, title, channel, subject, message_body, template_id, offer_text, frequency, next_run_utc, end_utc, is_active)
SELECT
    c.id,
    @title,
    @channel,
    @subject,
    @messageBody,
    @templateId,
    @offerText,
    @frequency,
    @nextRunUtc,
    @endUtc,
    1
FROM customers c
WHERE c.id = @customerId";

        if (ownerUserId.HasValue)
        {
            sql += "\n  AND c.owner_user_id = @ownerUserId";
        }

        sql += ";";

        var created = 0;

        foreach (var customerId in customerIds.Distinct())
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@customerId", customerId);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@channel", channel);
            cmd.Parameters.AddWithValue("@subject", subject);
            cmd.Parameters.AddWithValue("@messageBody", messageBody);
            cmd.Parameters.AddWithValue("@templateId", templateId);
            cmd.Parameters.AddWithValue("@offerText", offerText);
            cmd.Parameters.AddWithValue("@frequency", frequency);
            cmd.Parameters.AddWithValue("@nextRunUtc", startRunUtc);
            cmd.Parameters.AddWithValue("@endUtc", endUtc);
            if (ownerUserId.HasValue)
            {
                cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
            }
            created += await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return created;
    }

    public async Task<IReadOnlyList<ScheduledMessageListItem>> GetRecentAsync(int take = 200, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
SELECT s.id,
       s.customer_id,
       c.full_name,
       s.title,
       s.channel,
       s.frequency,
       s.next_run_utc,
       s.last_sent_utc,
       s.is_active,
       s.last_error
FROM scheduled_messages s
INNER JOIN customers c ON c.id = s.customer_id
";

        if (ownerUserId.HasValue)
        {
            sql += "WHERE c.owner_user_id = @ownerUserId\n";
        }

        sql += "ORDER BY s.id DESC\nLIMIT @take;";

        var list = new List<ScheduledMessageListItem>();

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
            var lastSentOrdinal = reader.GetOrdinal("last_sent_utc");
            var lastErrorOrdinal = reader.GetOrdinal("last_error");

            list.Add(new ScheduledMessageListItem
            {
                Id = reader.GetInt64("id"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("full_name"),
                Title = reader.GetString("title"),
                Channel = reader.GetString("channel"),
                Frequency = reader.GetString("frequency"),
                NextRunUtc = reader.GetDateTime("next_run_utc"),
                LastSentUtc = reader.IsDBNull(lastSentOrdinal) ? null : reader.GetDateTime(lastSentOrdinal),
                IsActive = reader.GetBoolean("is_active"),
                LastError = reader.IsDBNull(lastErrorOrdinal) ? null : reader.GetString(lastErrorOrdinal)
            });
        }

        return list;
    }

    public async Task<IReadOnlyList<ScheduledMessageDueItem>> GetDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT s.id,
       s.customer_id,
       c.owner_user_id,
       c.full_name,
       c.phone_number,
       c.whatsapp_number,
       c.email,
       s.title,
       s.channel,
       s.subject,
       s.message_body,
       s.template_id,
       s.offer_text,
       c.service_type,
       s.frequency,
       s.next_run_utc,
       s.end_utc
FROM scheduled_messages s
INNER JOIN customers c ON c.id = s.customer_id
WHERE s.is_active = 1
  AND s.next_run_utc <= @utcNow
  AND NOT (s.channel = 'whatsapp' AND c.whatsapp_opt_out = 1)
ORDER BY s.next_run_utc, s.id
LIMIT @batchSize;";

        var list = new List<ScheduledMessageDueItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@utcNow", utcNow);
        cmd.Parameters.AddWithValue("@batchSize", batchSize);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var phoneOrdinal = reader.GetOrdinal("phone_number");
            var whatsappOrdinal = reader.GetOrdinal("whatsapp_number");
            var emailOrdinal = reader.GetOrdinal("email");
            var subjectOrdinal = reader.GetOrdinal("subject");
            var endUtcOrdinal = reader.GetOrdinal("end_utc");

            list.Add(new ScheduledMessageDueItem
            {
                Id = reader.GetInt64("id"),
                CustomerId = reader.GetInt64("customer_id"),
                OwnerUserId = reader.IsDBNull(reader.GetOrdinal("owner_user_id")) ? 0 : reader.GetInt64("owner_user_id"),
                CustomerName = reader.GetString("full_name"),
                PhoneNumber = reader.IsDBNull(phoneOrdinal) ? null : reader.GetString(phoneOrdinal),
                WhatsAppNumber = reader.IsDBNull(whatsappOrdinal) ? null : reader.GetString(whatsappOrdinal),
                Email = reader.IsDBNull(emailOrdinal) ? null : reader.GetString(emailOrdinal),
                Title = reader.GetString("title"),
                Channel = reader.GetString("channel"),
                Subject = reader.IsDBNull(subjectOrdinal) ? null : reader.GetString(subjectOrdinal),
                MessageBody = reader.GetString("message_body"),
                TemplateId = reader.IsDBNull(reader.GetOrdinal("template_id")) ? null : reader.GetInt64("template_id"),
                OfferText = reader.IsDBNull(reader.GetOrdinal("offer_text")) ? null : reader.GetString("offer_text"),
                ServiceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? null : reader.GetString("service_type"),
                Frequency = reader.GetString("frequency"),
                NextRunUtc = reader.GetDateTime("next_run_utc"),
                EndUtc = reader.IsDBNull(endUtcOrdinal) ? null : reader.GetDateTime(endUtcOrdinal)
            });
        }

        return list;
    }

    public async Task<bool> PauseAsync(long scheduleId, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
UPDATE scheduled_messages
SET is_active = 0
WHERE id = @id";

        if (ownerUserId.HasValue)
        {
            sql += "\n  AND customer_id IN (SELECT id FROM customers WHERE owner_user_id = @ownerUserId)";
        }

        sql += ";";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", scheduleId);
        if (ownerUserId.HasValue)
        {
            cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
        }

        var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
        return affected > 0;
    }

    public async Task<bool> ResumeAsync(long scheduleId, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
UPDATE scheduled_messages
SET is_active = 1,
    attempts = 0,
    next_run_utc = IF(next_run_utc < UTC_TIMESTAMP(), UTC_TIMESTAMP(), next_run_utc)
WHERE id = @id";

        if (ownerUserId.HasValue)
        {
            sql += "\n  AND customer_id IN (SELECT id FROM customers WHERE owner_user_id = @ownerUserId)";
        }

        sql += ";";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", scheduleId);
        if (ownerUserId.HasValue)
        {
            cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
        }

        var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(long scheduleId, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        if (ownerUserId.HasValue)
        {
            const string ownershipSql = @"
SELECT COUNT(1)
FROM scheduled_messages s
INNER JOIN customers c ON c.id = s.customer_id
WHERE s.id = @id
  AND c.owner_user_id = @ownerUserId;";

            await using var ownershipCmd = connection.CreateCommand();
            ownershipCmd.Transaction = tx;
            ownershipCmd.CommandText = ownershipSql;
            ownershipCmd.Parameters.AddWithValue("@id", scheduleId);
            ownershipCmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
            var ownedCount = Convert.ToInt32(await ownershipCmd.ExecuteScalarAsync(cancellationToken));
            if (ownedCount == 0)
            {
                await tx.RollbackAsync(cancellationToken);
                return false;
            }
        }

        const string deleteLogsSql = @"
DELETE FROM scheduled_message_logs
WHERE schedule_id = @id;";

        await using (var deleteLogsCmd = connection.CreateCommand())
        {
            deleteLogsCmd.Transaction = tx;
            deleteLogsCmd.CommandText = deleteLogsSql;
            deleteLogsCmd.Parameters.AddWithValue("@id", scheduleId);
            await deleteLogsCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string deleteScheduleSql = @"
DELETE FROM scheduled_messages
WHERE id = @id;";

        int affected;
        await using (var deleteScheduleCmd = connection.CreateCommand())
        {
            deleteScheduleCmd.Transaction = tx;
            deleteScheduleCmd.CommandText = deleteScheduleSql;
            deleteScheduleCmd.Parameters.AddWithValue("@id", scheduleId);
            affected = await deleteScheduleCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return affected > 0;
    }

    public async Task MarkSentAsync(ScheduledMessageDueItem item, string destination, string? providerMessageId, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        var nextRunUtc = CalculateNextRunUtc(item);
        var isActive = nextRunUtc.HasValue;

        const string updateSql = @"
UPDATE scheduled_messages
SET next_run_utc = @nextRunUtc,
    last_sent_utc = UTC_TIMESTAMP(),
    is_active = @isActive,
    last_error = NULL,
    attempts = 0
WHERE id = @id;";

        await using (var updateCmd = connection.CreateCommand())
        {
            updateCmd.Transaction = tx;
            updateCmd.CommandText = updateSql;
            updateCmd.Parameters.AddWithValue("@nextRunUtc", nextRunUtc ?? DateTime.UtcNow);
            updateCmd.Parameters.AddWithValue("@isActive", isActive);
            updateCmd.Parameters.AddWithValue("@id", item.Id);
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string logSql = @"
INSERT INTO scheduled_message_logs
(schedule_id, customer_id, channel, destination, message_body, status, provider_message_id, error)
VALUES
(@scheduleId, @customerId, @channel, @destination, @messageBody, 'sent', @providerMessageId, NULL);";

        await using (var logCmd = connection.CreateCommand())
        {
            logCmd.Transaction = tx;
            logCmd.CommandText = logSql;
            logCmd.Parameters.AddWithValue("@scheduleId", item.Id);
            logCmd.Parameters.AddWithValue("@customerId", item.CustomerId);
            logCmd.Parameters.AddWithValue("@channel", item.Channel);
            logCmd.Parameters.AddWithValue("@destination", destination);
            logCmd.Parameters.AddWithValue("@messageBody", item.MessageBody);
            logCmd.Parameters.AddWithValue("@providerMessageId", providerMessageId);
            await logCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task MarkBlockedAsync(ScheduledMessageDueItem item, string destination, string error, CancellationToken cancellationToken = default)
    {
        var nextRunUtc = CalculateNextRunUtc(item);
        error = error.Length > 500 ? error[..500] : error;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
UPDATE scheduled_messages
SET next_run_utc = @nextRunUtc, is_active = @isActive, last_error = @error, attempts = 0
WHERE id = @id;

INSERT INTO scheduled_message_logs
(schedule_id, customer_id, channel, destination, message_body, status, provider_message_id, error)
VALUES (@id, @customerId, @channel, @destination, @messageBody, 'failed', NULL, @error);";
        cmd.Parameters.AddWithValue("@nextRunUtc", nextRunUtc ?? item.NextRunUtc);
        cmd.Parameters.AddWithValue("@isActive", nextRunUtc.HasValue);
        cmd.Parameters.AddWithValue("@error", error);
        cmd.Parameters.AddWithValue("@id", item.Id);
        cmd.Parameters.AddWithValue("@customerId", item.CustomerId);
        cmd.Parameters.AddWithValue("@channel", item.Channel);
        cmd.Parameters.AddWithValue("@destination", destination);
        cmd.Parameters.AddWithValue("@messageBody", item.MessageBody);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarkFailedAsync(long scheduleId, long customerId, string channel, string destination, string messageBody, string error, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        error = error.Length > 500 ? error[..500] : error;

        const string updateSql = @"
UPDATE scheduled_messages
SET next_run_utc = DATE_ADD(UTC_TIMESTAMP(), INTERVAL 30 MINUTE),
    last_error = @error,
    attempts = attempts + 1,
    is_active = IF(attempts >= 3, 0, is_active)
WHERE id = @id;";

        await using (var updateCmd = connection.CreateCommand())
        {
            updateCmd.Transaction = tx;
            updateCmd.CommandText = updateSql;
            updateCmd.Parameters.AddWithValue("@id", scheduleId);
            updateCmd.Parameters.AddWithValue("@error", error);
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string logSql = @"
INSERT INTO scheduled_message_logs
(schedule_id, customer_id, channel, destination, message_body, status, provider_message_id, error)
VALUES
(@scheduleId, @customerId, @channel, @destination, @messageBody, 'failed', NULL, @error);";

        await using (var logCmd = connection.CreateCommand())
        {
            logCmd.Transaction = tx;
            logCmd.CommandText = logSql;
            logCmd.Parameters.AddWithValue("@scheduleId", scheduleId);
            logCmd.Parameters.AddWithValue("@customerId", customerId);
            logCmd.Parameters.AddWithValue("@channel", channel);
            logCmd.Parameters.AddWithValue("@destination", destination);
            logCmd.Parameters.AddWithValue("@messageBody", messageBody);
            logCmd.Parameters.AddWithValue("@error", error);
            await logCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
    }

    private static DateTime? CalculateNextRunUtc(ScheduledMessageDueItem item)
    {
        var frequency = item.Frequency.Trim().ToLowerInvariant();

        DateTime? nextRunUtc = frequency switch
        {
            "daily" => item.NextRunUtc.AddDays(1),
            "weekly" => item.NextRunUtc.AddDays(7),
            "monthly" => item.NextRunUtc.AddMonths(1),
            _ => null
        };

        if (!nextRunUtc.HasValue)
        {
            return null;
        }

        if (item.EndUtc.HasValue && nextRunUtc.Value > item.EndUtc.Value)
        {
            return null;
        }

        return nextRunUtc;
    }
}
