using ServiceMitra.Data;
using ServiceMitra.Models;
using ServiceMitra.Models.Admin;

namespace ServiceMitra.Repositories;

public sealed class ReminderRepository : IReminderRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public ReminderRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<ReminderDueItem>> GetDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT rs.id AS schedule_id,
       rs.invoice_id,
       rs.customer_id,
       rs.channel,
       rs.template_key,
       c.full_name,
       c.phone_number,
       c.whatsapp_number,
       c.email,
       c.owner_user_id,
       c.service_type,
       c.whatsapp_opt_out,
       i.next_service_date
FROM reminder_schedules rs
INNER JOIN customers c ON c.id = rs.customer_id
INNER JOIN service_invoices i ON i.id = rs.invoice_id
WHERE rs.status = 'pending'
  AND rs.scheduled_for_utc <= @utcNow
  AND NOT (
        rs.channel = 'whatsapp'
    AND c.owner_user_id IS NOT NULL
    AND i.next_service_date >= CURDATE()
    AND (
          NOT EXISTS (SELECT 1 FROM shop_occasion_settings s
                      INNER JOIN message_templates t ON t.id = s.template_id AND t.owner_user_id = s.owner_user_id AND t.status = 'Approved'
                      WHERE s.owner_user_id = c.owner_user_id AND s.occasion_type = 'service' AND s.is_enabled = 1)
       OR (NOT EXISTS (SELECT 1 FROM shop_whatsapp_accounts a WHERE a.owner_user_id = c.owner_user_id AND a.is_active = 1)
           AND EXISTS (SELECT 1 FROM system_settings x WHERE x.setting_key = 'WhatsAppUseConsoleStub' AND x.setting_value = 'false'))
    ))
ORDER BY rs.id
LIMIT @batchSize;";

        var result = new List<ReminderDueItem>();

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
            var nextServiceDateOrdinal = reader.GetOrdinal("next_service_date");

            result.Add(new ReminderDueItem
            {
                ScheduleId = reader.GetInt64("schedule_id"),
                InvoiceId = reader.GetInt64("invoice_id"),
                CustomerId = reader.GetInt64("customer_id"),
                Channel = reader.GetString("channel"),
                TemplateKey = reader.GetString("template_key"),
                CustomerName = reader.GetString("full_name"),
                PhoneNumber = reader.IsDBNull(phoneOrdinal) ? null : reader.GetString(phoneOrdinal),
                WhatsAppNumber = reader.IsDBNull(whatsappOrdinal) ? null : reader.GetString(whatsappOrdinal),
                Email = reader.IsDBNull(emailOrdinal) ? null : reader.GetString(emailOrdinal),
                NextServiceDate = reader.IsDBNull(nextServiceDateOrdinal) ? null : reader.GetDateTime(nextServiceDateOrdinal),
                OwnerUserId = reader.IsDBNull(reader.GetOrdinal("owner_user_id")) ? 0 : reader.GetInt64("owner_user_id"),
                ServiceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? null : reader.GetString("service_type"),
                WhatsAppOptOut = reader.GetBoolean("whatsapp_opt_out")
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<WebhookDeliveryLogItem>> GetWebhookDeliveryLogsForExportAsync(WebhookDeliveryLogQuery query, CancellationToken cancellationToken = default)
    {
        query ??= new WebhookDeliveryLogQuery();

        var whereSql = BuildWebhookLogWhereClause(query, out var parameters);

        var sql = $@"
SELECT om.id,
       om.channel,
       om.destination,
       om.status,
       om.provider_status,
       om.provider_message_id,
       om.delivered_utc,
       om.read_utc,
       om.error,
       om.created_utc,
       om.updated_utc,
       c.id AS customer_id,
       c.full_name AS customer_name
FROM outbound_messages om
INNER JOIN customers c ON c.id = om.customer_id
{whereSql}
ORDER BY om.updated_utc DESC, om.id DESC;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var parameter in parameters)
        {
            cmd.Parameters.AddWithValue(parameter.Key, parameter.Value);
        }

        var result = new List<WebhookDeliveryLogItem>();

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var destinationOrdinal = reader.GetOrdinal("destination");
            var providerStatusOrdinal = reader.GetOrdinal("provider_status");
            var providerMessageIdOrdinal = reader.GetOrdinal("provider_message_id");
            var deliveredUtcOrdinal = reader.GetOrdinal("delivered_utc");
            var readUtcOrdinal = reader.GetOrdinal("read_utc");
            var errorOrdinal = reader.GetOrdinal("error");

            result.Add(new WebhookDeliveryLogItem
            {
                Id = reader.GetInt64("id"),
                Channel = reader.GetString("channel"),
                Destination = reader.IsDBNull(destinationOrdinal) ? null : reader.GetString(destinationOrdinal),
                Status = reader.GetString("status"),
                ProviderStatus = reader.IsDBNull(providerStatusOrdinal) ? null : reader.GetString(providerStatusOrdinal),
                ProviderMessageId = reader.IsDBNull(providerMessageIdOrdinal) ? null : reader.GetString(providerMessageIdOrdinal),
                DeliveredUtc = reader.IsDBNull(deliveredUtcOrdinal) ? null : reader.GetDateTime(deliveredUtcOrdinal),
                ReadUtc = reader.IsDBNull(readUtcOrdinal) ? null : reader.GetDateTime(readUtcOrdinal),
                Error = reader.IsDBNull(errorOrdinal) ? null : reader.GetString(errorOrdinal),
                CreatedUtc = reader.GetDateTime("created_utc"),
                UpdatedUtc = reader.GetDateTime("updated_utc"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("customer_name")
            });
        }

        return result;
    }

    public async Task MarkSentAsync(long scheduleId, long customerId, string channel, string destination, string messageBody, string? providerMessageId, MessageMeta meta, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        const string updateSql = @"
UPDATE reminder_schedules
SET status = 'sent',
    sent_utc = UTC_TIMESTAMP(),
    last_error = NULL
WHERE id = @scheduleId;";

        await using (var updateCmd = connection.CreateCommand())
        {
            updateCmd.Transaction = tx;
            updateCmd.CommandText = updateSql;
            updateCmd.Parameters.AddWithValue("@scheduleId", scheduleId);
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string logSql = @"
INSERT INTO outbound_messages (schedule_id, customer_id, channel, destination, message_body, status, provider_message_id, error,
                               template_id, template_params, promotional, subject)
VALUES (@scheduleId, @customerId, @channel, @destination, @messageBody, @status, @providerMessageId, NULL,
        @templateId, @params, @promotional, @subject);";

        await using (var logCmd = connection.CreateCommand())
        {
            logCmd.Transaction = tx;
            logCmd.CommandText = logSql;
            logCmd.Parameters.AddWithValue("@scheduleId", scheduleId);
            logCmd.Parameters.AddWithValue("@customerId", customerId);
            logCmd.Parameters.AddWithValue("@channel", channel);
            logCmd.Parameters.AddWithValue("@destination", destination);
            logCmd.Parameters.AddWithValue("@messageBody", messageBody);
            logCmd.Parameters.AddWithValue("@status", "sent");
            logCmd.Parameters.AddWithValue("@providerMessageId", providerMessageId);
            logCmd.Parameters.AddWithValue("@templateId", meta.TemplateId);
            logCmd.Parameters.AddWithValue("@params", meta.Parameters is null ? null : System.Text.Json.JsonSerializer.Serialize(meta.Parameters));
            logCmd.Parameters.AddWithValue("@promotional", meta.Promotional);
            logCmd.Parameters.AddWithValue("@subject", meta.Subject);
            await logCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task MarkFailedAsync(long scheduleId, long customerId, string channel, string destination, string messageBody, string error, MessageMeta meta, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        error = error.Length > 500 ? error[..500] : error;

        const string updateSql = @"
UPDATE reminder_schedules
SET status = 'failed',
    last_error = @error
WHERE id = @scheduleId;";

        await using (var updateCmd = connection.CreateCommand())
        {
            updateCmd.Transaction = tx;
            updateCmd.CommandText = updateSql;
            updateCmd.Parameters.AddWithValue("@scheduleId", scheduleId);
            updateCmd.Parameters.AddWithValue("@error", error);
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string logSql = @"
INSERT INTO outbound_messages (schedule_id, customer_id, channel, destination, message_body, status, provider_message_id, error,
                               template_id, template_params, promotional, subject)
VALUES (@scheduleId, @customerId, @channel, @destination, @messageBody, @status, NULL, @error,
        @templateId, @params, @promotional, @subject);";

        await using (var logCmd = connection.CreateCommand())
        {
            logCmd.Transaction = tx;
            logCmd.CommandText = logSql;
            logCmd.Parameters.AddWithValue("@scheduleId", scheduleId);
            logCmd.Parameters.AddWithValue("@customerId", customerId);
            logCmd.Parameters.AddWithValue("@channel", channel);
            logCmd.Parameters.AddWithValue("@destination", destination);
            logCmd.Parameters.AddWithValue("@messageBody", messageBody);
            logCmd.Parameters.AddWithValue("@status", "failed");
            logCmd.Parameters.AddWithValue("@error", error);
            logCmd.Parameters.AddWithValue("@templateId", meta.TemplateId);
            logCmd.Parameters.AddWithValue("@params", meta.Parameters is null ? null : System.Text.Json.JsonSerializer.Serialize(meta.Parameters));
            logCmd.Parameters.AddWithValue("@promotional", meta.Promotional);
            logCmd.Parameters.AddWithValue("@subject", meta.Subject);
            await logCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task<bool> UpdateOutboundStatusByProviderMessageIdAsync(long ownerUserId, string providerMessageId, string status, string? error, DateTime? webhookUtc, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerMessageId) || string.IsNullOrWhiteSpace(status))
        {
            return false;
        }

        var normalizedStatus = status.Trim().ToLowerInvariant();
        var stampUtc = webhookUtc?.ToUniversalTime() ?? DateTime.UtcNow;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
UPDATE outbound_messages
SET status = @status,
    provider_status = @status,
    error = CASE WHEN @error IS NULL OR @error = '' THEN error ELSE @error END,
    delivered_utc = CASE WHEN @status = 'delivered' THEN COALESCE(delivered_utc, @stampUtc) ELSE delivered_utc END,
    read_utc = CASE WHEN @status = 'read' THEN COALESCE(read_utc, @stampUtc) ELSE read_utc END,
    updated_utc = CURRENT_TIMESTAMP
WHERE provider_message_id = @providerMessageId
  AND customer_id IN (SELECT id FROM customers WHERE COALESCE(owner_user_id, 0) = @owner)
ORDER BY id DESC
LIMIT 1;";

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@status", normalizedStatus);
        cmd.Parameters.AddWithValue("@error", string.IsNullOrWhiteSpace(error) ? null : error.Trim());
        cmd.Parameters.AddWithValue("@stampUtc", stampUtc);
        cmd.Parameters.AddWithValue("@owner", ownerUserId);
        cmd.Parameters.AddWithValue("@providerMessageId", providerMessageId.Trim());

        var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
        return affected > 0;
    }

    public async Task<int> SaveInboundWhatsAppMessagesAsync(long ownerUserId, IReadOnlyList<InboundWhatsAppMessage> messages, string rawPayload, CancellationToken cancellationToken = default)
    {
        if (messages.Count == 0)
        {
            return 0;
        }

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        var savedCount = 0;
        var customerLookup = new Dictionary<string, long?>(StringComparer.Ordinal);

        foreach (var message in messages)
        {
            var normalizedFrom = NormalizePhone(message.FromNumber);
            if (!customerLookup.TryGetValue(normalizedFrom, out var customerId))
            {
                customerId = await FindCustomerByWhatsAppNumberAsync(connection, tx, ownerUserId, normalizedFrom, cancellationToken);
                customerLookup[normalizedFrom] = customerId;
            }

            const string insertSql = @"
INSERT INTO inbound_whatsapp_messages (
    provider_message_id,
    wa_id,
    from_number,
    customer_id,
    profile_name,
    message_type,
    message_text,
    message_utc,
    raw_payload,
    owner_user_id)
VALUES (
    @providerMessageId,
    @waId,
    @fromNumber,
    @customerId,
    @profileName,
    @messageType,
    @messageText,
    @messageUtc,
    @rawPayload,
    @owner);";

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@providerMessageId", Normalize(message.ProviderMessageId));
            cmd.Parameters.AddWithValue("@waId", Normalize(message.WaId));
            cmd.Parameters.AddWithValue("@fromNumber", Normalize(message.FromNumber));
            cmd.Parameters.AddWithValue("@customerId", customerId);
            cmd.Parameters.AddWithValue("@profileName", Normalize(message.ProfileName));
            cmd.Parameters.AddWithValue("@messageType", string.IsNullOrWhiteSpace(message.MessageType) ? "text" : message.MessageType.Trim().ToLowerInvariant());
            cmd.Parameters.AddWithValue("@messageText", Normalize(message.MessageText));
            cmd.Parameters.AddWithValue("@messageUtc", message.MessageUtc?.ToUniversalTime());
            cmd.Parameters.AddWithValue("@rawPayload", rawPayload);
            cmd.Parameters.AddWithValue("@owner", ownerUserId);

            savedCount += await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return savedCount;
    }

    public async Task<int> CountWebhookDeliveryLogsAsync(WebhookDeliveryLogQuery query, CancellationToken cancellationToken = default)
    {
        query ??= new WebhookDeliveryLogQuery();

        var whereSql = BuildWebhookLogWhereClause(query, out var parameters);
        var sql = $@"
SELECT COUNT(1)
FROM outbound_messages om
INNER JOIN customers c ON c.id = om.customer_id
{whereSql};";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var parameter in parameters)
        {
            cmd.Parameters.AddWithValue(parameter.Key, parameter.Value);
        }

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    public async Task<IReadOnlyList<WebhookDeliveryLogItem>> GetWebhookDeliveryLogsAsync(WebhookDeliveryLogQuery query, CancellationToken cancellationToken = default)
    {
        query ??= new WebhookDeliveryLogQuery();

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 5, 200);
        var offset = (page - 1) * pageSize;

        var whereSql = BuildWebhookLogWhereClause(query, out var parameters);

        var sql = $@"
SELECT om.id,
       om.channel,
       om.destination,
       om.status,
       om.provider_status,
       om.provider_message_id,
       om.delivered_utc,
       om.read_utc,
       om.error,
       om.created_utc,
       om.updated_utc,
       c.id AS customer_id,
       c.full_name AS customer_name
FROM outbound_messages om
INNER JOIN customers c ON c.id = om.customer_id
{whereSql}
ORDER BY om.updated_utc DESC, om.id DESC
LIMIT @limit OFFSET @offset;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var parameter in parameters)
        {
            cmd.Parameters.AddWithValue(parameter.Key, parameter.Value);
        }
        cmd.Parameters.AddWithValue("@limit", pageSize);
        cmd.Parameters.AddWithValue("@offset", offset);

        var result = new List<WebhookDeliveryLogItem>();

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var destinationOrdinal = reader.GetOrdinal("destination");
            var providerStatusOrdinal = reader.GetOrdinal("provider_status");
            var providerMessageIdOrdinal = reader.GetOrdinal("provider_message_id");
            var deliveredUtcOrdinal = reader.GetOrdinal("delivered_utc");
            var readUtcOrdinal = reader.GetOrdinal("read_utc");
            var errorOrdinal = reader.GetOrdinal("error");

            result.Add(new WebhookDeliveryLogItem
            {
                Id = reader.GetInt64("id"),
                Channel = reader.GetString("channel"),
                Destination = reader.IsDBNull(destinationOrdinal) ? null : reader.GetString(destinationOrdinal),
                Status = reader.GetString("status"),
                ProviderStatus = reader.IsDBNull(providerStatusOrdinal) ? null : reader.GetString(providerStatusOrdinal),
                ProviderMessageId = reader.IsDBNull(providerMessageIdOrdinal) ? null : reader.GetString(providerMessageIdOrdinal),
                DeliveredUtc = reader.IsDBNull(deliveredUtcOrdinal) ? null : reader.GetDateTime(deliveredUtcOrdinal),
                ReadUtc = reader.IsDBNull(readUtcOrdinal) ? null : reader.GetDateTime(readUtcOrdinal),
                Error = reader.IsDBNull(errorOrdinal) ? null : reader.GetString(errorOrdinal),
                CreatedUtc = reader.GetDateTime("created_utc"),
                UpdatedUtc = reader.GetDateTime("updated_utc"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("customer_name")
            });
        }

        return result;
    }

    private static string BuildWebhookLogWhereClause(WebhookDeliveryLogQuery query, out Dictionary<string, object> parameters)
    {
        var conditions = new List<string>();
        parameters = new Dictionary<string, object>();

        var search = Normalize(query.Search);
        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add("(c.full_name LIKE @search OR om.destination LIKE @search OR om.provider_message_id LIKE @search OR om.error LIKE @search)");
            parameters["@search"] = $"%{search}%";
        }

        var channel = Normalize(query.Channel)?.ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(channel) && channel != "all")
        {
            conditions.Add("om.channel = @channel");
            parameters["@channel"] = channel;
        }

        var status = Normalize(query.Status)?.ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(status) && status != "all")
        {
            conditions.Add("COALESCE(NULLIF(om.provider_status, ''), om.status) = @status");
            parameters["@status"] = status;
        }

        if (query.FromUtc.HasValue)
        {
            conditions.Add("om.updated_utc >= @fromUtc");
            parameters["@fromUtc"] = query.FromUtc.Value;
        }

        if (query.ToUtc.HasValue)
        {
            conditions.Add("om.updated_utc < @toExclusiveUtc");
            parameters["@toExclusiveUtc"] = query.ToUtc.Value.AddDays(1);
        }

        if (conditions.Count == 0)
        {
            return string.Empty;
        }

        return "WHERE " + string.Join(" AND ", conditions);
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string NormalizePhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Replace(" ", string.Empty).Replace("+", string.Empty).Trim();
    }

    private static async Task<long?> FindCustomerByWhatsAppNumberAsync(
        MySqlConnector.MySqlConnection connection,
        MySqlConnector.MySqlTransaction tx,
        long ownerUserId,
        string normalizedFrom,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(normalizedFrom))
        {
            return null;
        }

        const string customerSql = @"
SELECT id
FROM customers
WHERE REPLACE(REPLACE(whatsapp_number, '+', ''), ' ', '') = @number
  AND COALESCE(owner_user_id, 0) = @owner
ORDER BY id DESC
LIMIT 1;";

        await using var customerCmd = connection.CreateCommand();
        customerCmd.Transaction = tx;
        customerCmd.CommandText = customerSql;
        customerCmd.Parameters.AddWithValue("@number", normalizedFrom);
        customerCmd.Parameters.AddWithValue("@owner", ownerUserId);

        var customerIdObj = await customerCmd.ExecuteScalarAsync(cancellationToken);
        return customerIdObj is null ? null : Convert.ToInt64(customerIdObj);
    }
}
