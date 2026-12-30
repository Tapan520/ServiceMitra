using System.Text.Json;
using MySqlConnector;
using ServiceMitra.Data;
using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public sealed class MessageControlRepository : IMessageControlRepository
{
    // The webhook can report "read" without "delivered", so the status is worked out from both columns.
    private const string StatusSql = @"CASE
    WHEN om.status = 'failed' THEN 'failed'
    WHEN om.read_utc IS NOT NULL OR om.status = 'read' THEN 'read'
    WHEN om.delivered_utc IS NOT NULL OR om.status = 'delivered' THEN 'delivered'
    ELSE 'sent' END";

    // created_utc is filled by the database clock, which is not always UTC (a local Windows MySQL is not).
    private const string ClockOffset = "TIMESTAMPDIFF(MINUTE, UTC_TIMESTAMP(), NOW())";

    private readonly IMySqlConnectionFactory _connectionFactory;

    public MessageControlRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<(long OwnerUserId, bool OptedOut, bool Consent)?> GetSendStateAsync(long customerId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = Command(connection,
            "SELECT COALESCE(owner_user_id, 0) AS owner_id, whatsapp_opt_out, marketing_consent FROM customers WHERE id = @id;",
            ("@id", customerId));
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return (reader.GetInt64("owner_id"), reader.GetBoolean("whatsapp_opt_out"), reader.GetBoolean("marketing_consent"));
    }

    public async Task<bool> TryReserveAsync(long ownerUserId, string period, CancellationToken cancellationToken = default)
    {
        await ExecuteAsync("INSERT IGNORE INTO shop_message_usage (owner_user_id, period, used) VALUES (@owner, @period, 0);",
            cancellationToken, ("@owner", ownerUserId), ("@period", period));

        // One statement, so two workers cannot both take the last message.
        return await ExecuteAsync(@"UPDATE shop_message_usage
SET used = used + 1
WHERE owner_user_id = @owner AND period = @period
  AND used < COALESCE((SELECT monthly_message_limit FROM app_users WHERE id = @owner), 2147483647);",
            cancellationToken, ("@owner", ownerUserId), ("@period", period)) == 1;
    }

    public Task ReleaseAsync(long ownerUserId, string period, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE shop_message_usage SET used = used - 1 WHERE owner_user_id = @owner AND period = @period AND used > 0;",
            cancellationToken, ("@owner", ownerUserId), ("@period", period));

    public async Task<ShopUsage> GetUsageAsync(long ownerUserId, string period, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = Command(connection, @"SELECT CAST(u.monthly_message_limit AS SIGNED) AS monthly_limit, CAST(COALESCE(m.used, 0) AS SIGNED) AS used
FROM app_users u
LEFT JOIN shop_message_usage m ON m.owner_user_id = u.id AND m.period = @period
WHERE u.id = @owner;",
            ("@owner", ownerUserId), ("@period", period));
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new ShopUsage(null, 0);
        }

        var limit = reader.GetOrdinal("monthly_limit");
        return new ShopUsage(reader.IsDBNull(limit) ? null : reader.GetInt64(limit), reader.GetInt64("used"));
    }

    public Task SetMonthlyLimitAsync(long ownerUserId, int? limit, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE app_users SET monthly_message_limit = @limit WHERE id = @owner;",
            cancellationToken, ("@limit", limit), ("@owner", ownerUserId));

    public async Task<DeliverySummary> GetDeliverySummaryAsync(DeliveryQuery query, CancellationToken cancellationToken = default)
    {
        var (where, args) = Filter(query with { Status = "all" });
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = Command(connection, $@"SELECT COUNT(*) AS total,
       CAST(COALESCE(SUM({StatusSql} IN ('delivered', 'read')), 0) AS SIGNED) AS delivered,
       CAST(COALESCE(SUM({StatusSql} = 'read'), 0) AS SIGNED) AS seen,
       CAST(COALESCE(SUM({StatusSql} = 'failed'), 0) AS SIGNED) AS failed
FROM outbound_messages om
INNER JOIN customers c ON c.id = om.customer_id
{where};", args);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new DeliverySummary(reader.GetInt64("total"), reader.GetInt64("delivered"), reader.GetInt64("seen"), reader.GetInt64("failed"));
    }

    public async Task<int> CountDeliveriesAsync(DeliveryQuery query, CancellationToken cancellationToken = default)
    {
        var (where, args) = Filter(query);
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = Command(connection,
            $"SELECT COUNT(*) FROM outbound_messages om INNER JOIN customers c ON c.id = om.customer_id {where};", args);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<DeliveryItem>> GetDeliveriesAsync(DeliveryQuery query, int skip, int take, CancellationToken cancellationToken = default)
    {
        var (where, args) = Filter(query);
        await using var connection = await OpenAsync(cancellationToken);

        // Not resendable: logged before this feature, shop WhatsApp without a template, or a later attempt got through.
        await using var cmd = Command(connection, $@"SELECT om.id, om.customer_id, c.full_name, om.channel, om.message_body, om.error,
       DATE_SUB(om.created_utc, INTERVAL {ClockOffset} MINUTE) AS sent_utc,
       {StatusSql} AS delivery_status,
       (om.resent_utc IS NOT NULL) AS resent,
       (om.status = 'failed' AND om.resent_utc IS NULL AND om.promotional IS NOT NULL
        AND (om.channel <> 'whatsapp' OR om.template_id IS NOT NULL)
        AND NOT EXISTS (SELECT 1 FROM outbound_messages later
                        WHERE later.customer_id = om.customer_id AND later.channel = om.channel
                          AND later.message_body = om.message_body AND later.id > om.id AND later.status <> 'failed')) AS can_resend
FROM outbound_messages om
INNER JOIN customers c ON c.id = om.customer_id
{where}
ORDER BY om.id DESC
LIMIT {Math.Max(1, take)} OFFSET {Math.Max(0, skip)};", args);

        var result = new List<DeliveryItem>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var error = reader.GetOrdinal("error");
            result.Add(new DeliveryItem
            {
                Id = reader.GetInt64("id"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("full_name"),
                Channel = reader.GetString("channel"),
                MessageBody = reader.GetString("message_body"),
                Error = reader.IsDBNull(error) ? null : reader.GetString(error),
                CreatedUtc = reader.GetDateTime("sent_utc"),
                Status = reader.GetString("delivery_status"),
                ResentAlready = reader.GetBoolean("resent"),
                CanResend = reader.GetBoolean("can_resend")
            });
        }

        return result;
    }

    public async Task<ResendItem?> ClaimResendAsync(long id, long ownerUserId, CancellationToken cancellationToken = default)
    {
        var claimed = await ExecuteAsync(@"UPDATE outbound_messages
SET resent_utc = UTC_TIMESTAMP()
WHERE id = @id AND status = 'failed' AND resent_utc IS NULL AND promotional IS NOT NULL
  AND customer_id IN (SELECT id FROM customers WHERE owner_user_id = @owner);",
            cancellationToken, ("@id", id), ("@owner", ownerUserId));
        if (claimed != 1)
        {
            return null;
        }

        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = Command(connection,
            "SELECT customer_id, channel, message_body, template_id, template_params, promotional, subject, source FROM outbound_messages WHERE id = @id;",
            ("@id", id));
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        string? Text(string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }

        var templateId = reader.GetOrdinal("template_id");
        var parameters = Text("template_params");
        return new ResendItem
        {
            Id = id,
            CustomerId = reader.GetInt64("customer_id"),
            Channel = reader.GetString("channel"),
            MessageBody = reader.GetString("message_body"),
            Meta = new MessageMeta(
                reader.IsDBNull(templateId) ? null : reader.GetInt64(templateId),
                parameters is null ? null : JsonSerializer.Deserialize<string[]>(parameters),
                reader.GetBoolean("promotional"),
                Text("subject"),
                Text("source"))
        };
    }

    public Task UndoResendClaimAsync(long id, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE outbound_messages SET resent_utc = NULL WHERE id = @id;", cancellationToken, ("@id", id));

    public async Task CancelRetryAsync(long customerId, string channel, string source, CancellationToken cancellationToken = default)
    {
        var parts = source.Split(':');
        if (parts.Length >= 3 && parts[0] == "occasion" && int.TryParse(parts[^1], out var year))
        {
            // The key itself can contain a colon, as in "festival:12".
            await ExecuteAsync(@"UPDATE occasion_dispatch_log SET status = 'sent', error = NULL, updated_utc = UTC_TIMESTAMP()
WHERE customer_id = @customer AND occasion_key = @key AND occasion_year = @year AND channel = @channel;",
                cancellationToken, ("@customer", customerId), ("@key", string.Join(':', parts[1..^1])), ("@year", year), ("@channel", channel));
        }
        else if (parts.Length == 2 && parts[0] == "schedule" && long.TryParse(parts[1], out var scheduleId))
        {
            // A repeating schedule moves to its next date; a one-off one is finished.
            await ExecuteAsync(@"UPDATE scheduled_messages
SET next_run_utc = CASE frequency WHEN 'weekly' THEN DATE_ADD(next_run_utc, INTERVAL 7 DAY)
                                  WHEN 'monthly' THEN DATE_ADD(next_run_utc, INTERVAL 1 MONTH)
                                  ELSE next_run_utc END,
    is_active = CASE WHEN frequency IN ('weekly', 'monthly') THEN is_active ELSE 0 END,
    last_sent_utc = UTC_TIMESTAMP(), last_error = NULL, attempts = 0
WHERE id = @id AND customer_id = @customer AND last_error IS NOT NULL;",
                cancellationToken, ("@id", scheduleId), ("@customer", customerId));
        }
    }

    private static (string Where, (string, object?)[] Args) Filter(DeliveryQuery query)
    {
        var where = $"WHERE c.owner_user_id = @owner AND om.created_utc >= DATE_ADD(@from, INTERVAL {ClockOffset} MINUTE)"
            + $" AND om.created_utc < DATE_ADD(@to, INTERVAL {ClockOffset} MINUTE)";
        var args = new List<(string, object?)> { ("@owner", query.OwnerUserId), ("@from", query.FromUtc), ("@to", query.ToUtc) };
        if (query.Channel != "all")
        {
            where += " AND om.channel = @channel";
            args.Add(("@channel", query.Channel));
        }

        if (query.Status != "all")
        {
            where += $" AND {StatusSql} = @status";
            args.Add(("@status", query.Status));
        }

        return (where, args.ToArray());
    }

    private async Task<MySqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static MySqlCommand Command(MySqlConnection connection, string sql, params (string Name, object? Value)[] args)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
        {
            cmd.Parameters.AddWithValue(name, value);
        }

        return cmd;
    }

    private async Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] args)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = Command(connection, sql, args);
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
