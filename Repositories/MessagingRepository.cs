using MySqlConnector;
using ServiceMitra.Data;
using ServiceMitra.Models;
using ServiceMitra.Notifications;

namespace ServiceMitra.Repositories;

public sealed class MessagingRepository : IMessagingRepository
{
    private const string TemplateColumns =
        "id, owner_user_id, display_name, occasion_type, meta_template_name, language_code, category, body_text, variables, email_subject, status";

    private const string SettingColumns =
        "owner_user_id, occasion_type, template_id, send_whatsapp, send_sms, send_email, send_time, offer_text, is_enabled";

    private readonly IMySqlConnectionFactory _connectionFactory;

    public MessagingRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<IReadOnlyList<MessageTemplate>> GetTemplatesAsync(long ownerUserId, CancellationToken cancellationToken = default) =>
        QueryAsync($"SELECT {TemplateColumns} FROM message_templates WHERE owner_user_id = @owner ORDER BY occasion_type, display_name;",
            MapTemplate, cancellationToken, ("@owner", ownerUserId));

    public async Task<MessageTemplate?> GetTemplateAsync(long id, CancellationToken cancellationToken = default)
    {
        var rows = await QueryAsync($"SELECT {TemplateColumns} FROM message_templates WHERE id = @id;", MapTemplate, cancellationToken, ("@id", id));
        return rows.FirstOrDefault();
    }

    public async Task SaveTemplateAsync(MessageTemplate template, long? userId, CancellationToken cancellationToken = default)
    {
        var sql = template.Id == 0
            ? @"INSERT INTO message_templates (owner_user_id, display_name, occasion_type, meta_template_name, language_code, category, body_text, variables, email_subject, status, created_by_user_id)
VALUES (@owner, @name, @occasion, @meta, @language, @category, @body, @variables, @subject, @status, @userId);"
            : @"UPDATE message_templates
SET display_name = @name, occasion_type = @occasion, meta_template_name = @meta, language_code = @language,
    category = @category, body_text = @body, variables = @variables, email_subject = @subject, status = @status
WHERE id = @id;";

        await ExecuteAsync(sql, cancellationToken,
            ("@id", template.Id),
            ("@owner", template.OwnerUserId),
            ("@name", template.DisplayName),
            ("@occasion", template.OccasionType),
            ("@meta", template.MetaTemplateName),
            ("@language", template.LanguageCode),
            ("@category", template.Category),
            ("@body", template.BodyText),
            ("@variables", template.Variables),
            ("@subject", template.EmailSubject),
            ("@status", template.Status),
            ("@userId", userId));
    }

    public Task SetTemplateStatusAsync(long id, string status, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE message_templates SET status = @status WHERE id = @id;", cancellationToken, ("@id", id), ("@status", status));

    public Task<IReadOnlyList<ShopOccasionSetting>> GetSettingsAsync(long ownerUserId, CancellationToken cancellationToken = default) =>
        QueryAsync($"SELECT {SettingColumns} FROM shop_occasion_settings WHERE owner_user_id = @owner;", MapSetting, cancellationToken, ("@owner", ownerUserId));

    public Task<IReadOnlyList<ShopOccasionSetting>> GetEnabledOccasionSettingsAsync(CancellationToken cancellationToken = default) =>
        QueryAsync($"SELECT {SettingColumns} FROM shop_occasion_settings WHERE is_enabled = 1 AND occasion_type IN ('birthday', 'anniversary');", MapSetting, cancellationToken);

    public async Task<ShopOccasionSetting?> GetShopSettingAsync(long ownerUserId, string occasionType, CancellationToken cancellationToken = default)
    {
        // Only the shop's own template can be sent from the shop's WhatsApp account.
        var rows = await QueryAsync(
            $@"SELECT {SettingColumns} FROM shop_occasion_settings
WHERE occasion_type = @type AND is_enabled = 1 AND owner_user_id = @owner
  AND template_id IN (SELECT id FROM message_templates WHERE owner_user_id = @owner);",
            MapSetting, cancellationToken, ("@owner", ownerUserId), ("@type", occasionType));
        return rows.FirstOrDefault();
    }

    public Task SaveSettingAsync(ShopOccasionSetting s, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            @"INSERT INTO shop_occasion_settings (owner_user_id, occasion_type, template_id, send_whatsapp, send_sms, send_email, send_time, offer_text, is_enabled)
VALUES (@owner, @occasion, @template, @wa, @sms, @email, @time, @offer, @enabled)
ON DUPLICATE KEY UPDATE template_id = @template, send_whatsapp = @wa, send_sms = @sms, send_email = @email,
    send_time = @time, offer_text = @offer, is_enabled = @enabled;",
            cancellationToken,
            ("@owner", s.OwnerUserId), ("@occasion", s.OccasionType), ("@template", s.TemplateId),
            ("@wa", s.SendWhatsApp), ("@sms", s.SendSms), ("@email", s.SendEmail),
            ("@time", s.SendTime), ("@offer", s.OfferText), ("@enabled", s.IsEnabled));

    public Task DeleteSettingAsync(long ownerUserId, string occasionType, CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM shop_occasion_settings WHERE owner_user_id = @owner AND occasion_type = @occasion;", cancellationToken,
            ("@owner", ownerUserId), ("@occasion", occasionType));

    public Task<IReadOnlyList<SpecialOccasion>> GetSpecialOccasionsAsync(long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var where = ownerUserId.HasValue ? "WHERE owner_user_id = @owner" : string.Empty;
        return QueryAsync(
            $@"SELECT id, owner_user_id, title, occasion_date, repeats_yearly, template_id, send_whatsapp, send_sms, send_email, send_time, offer_text
FROM shop_special_occasions {where} ORDER BY occasion_date, id;",
            MapOccasion, cancellationToken, ("@owner", ownerUserId ?? 0));
    }

    public Task AddSpecialOccasionAsync(SpecialOccasion o, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            @"INSERT INTO shop_special_occasions (owner_user_id, title, occasion_date, repeats_yearly, template_id, send_whatsapp, send_sms, send_email, send_time, offer_text)
VALUES (@owner, @title, @date, @yearly, @template, @wa, @sms, @email, @time, @offer);",
            cancellationToken,
            ("@owner", o.OwnerUserId), ("@title", o.Title), ("@date", o.OccasionDate.Date), ("@yearly", o.RepeatsYearly),
            ("@template", o.TemplateId), ("@wa", o.SendWhatsApp), ("@sms", o.SendSms), ("@email", o.SendEmail),
            ("@time", o.SendTime), ("@offer", o.OfferText));

    public Task DeleteSpecialOccasionAsync(long id, long ownerUserId, CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM shop_special_occasions WHERE id = @id AND owner_user_id = @owner;", cancellationToken,
            ("@id", id), ("@owner", ownerUserId));

    public async Task<string?> GetShopNameAsync(long ownerUserId, CancellationToken cancellationToken = default)
    {
        if (ownerUserId == 0)
        {
            return null;
        }

        var rows = await QueryAsync(
            @"SELECT COALESCE(s.shop_name, u.full_name) AS name
FROM app_users u LEFT JOIN shops s ON s.shop_owner_user_id = u.id
WHERE u.id = @owner;",
            r => r.GetString("name"), cancellationToken, ("@owner", ownerUserId));
        return rows.FirstOrDefault();
    }

    public async Task<bool> TryClaimOccasionAsync(long customerId, string occasionKey, int year, string channel, CancellationToken cancellationToken = default)
    {
        var args = new (string, object?)[] { ("@customer", customerId), ("@key", occasionKey), ("@year", year), ("@channel", channel) };

        var inserted = await ExecuteAsync(
            @"INSERT IGNORE INTO occasion_dispatch_log (customer_id, occasion_key, occasion_year, channel, status, attempts, updated_utc)
VALUES (@customer, @key, @year, @channel, 'sending', 1, UTC_TIMESTAMP());",
            cancellationToken, args);

        if (inserted == 1)
        {
            return true;
        }

        // Retry a failed send at most twice more, 30 minutes apart.
        var retried = await ExecuteAsync(
            @"UPDATE occasion_dispatch_log
SET status = 'sending', attempts = attempts + 1, updated_utc = UTC_TIMESTAMP()
WHERE customer_id = @customer AND occasion_key = @key AND occasion_year = @year AND channel = @channel
  AND status = 'failed' AND attempts < 3 AND updated_utc < DATE_SUB(UTC_TIMESTAMP(), INTERVAL 30 MINUTE);",
            cancellationToken, args);

        return retried == 1;
    }

    public async Task CompleteOccasionAsync(long customerId, string occasionKey, int year, string channel, string destination, string messageBody, NotificationResult result, MessageMeta meta, CancellationToken cancellationToken = default)
    {
        var shortError = result.Error is { Length: > 500 } ? result.Error[..500] : result.Error;

        // A blocked greeting uses up its retries: trying again in 30 minutes would only fail again.
        await ExecuteAsync(
            @"UPDATE occasion_dispatch_log
SET status = @status, error = @error, attempts = IF(@blocked, 3, attempts), updated_utc = UTC_TIMESTAMP()
WHERE customer_id = @customer AND occasion_key = @key AND occasion_year = @year AND channel = @channel;",
            cancellationToken,
            ("@customer", customerId), ("@key", occasionKey), ("@year", year), ("@channel", channel),
            ("@status", result.Success ? "sent" : "failed"), ("@error", shortError), ("@blocked", result.Blocked));

        await LogOutboundAsync(customerId, channel, destination, messageBody, result,
            meta with { Source = $"occasion:{occasionKey}:{year}" }, cancellationToken);
    }

    public Task LogOutboundAsync(long customerId, string channel, string destination, string messageBody, NotificationResult result, MessageMeta meta, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            @"INSERT INTO outbound_messages (schedule_id, customer_id, channel, destination, message_body, status, provider_message_id, error,
                               template_id, template_params, promotional, subject, source)
VALUES (NULL, @customer, @channel, @destination, @body, @status, @providerId, @error,
        @templateId, @params, @promotional, @subject, @source);",
            cancellationToken,
            ("@customer", customerId), ("@channel", channel), ("@destination", destination), ("@body", messageBody),
            ("@status", result.Success ? "sent" : "failed"), ("@providerId", result.ProviderMessageId),
            ("@error", result.Error is { Length: > 500 } ? result.Error[..500] : result.Error),
            ("@templateId", meta.TemplateId),
            ("@params", meta.Parameters is null ? null : System.Text.Json.JsonSerializer.Serialize(meta.Parameters)),
            ("@promotional", meta.Promotional), ("@subject", meta.Subject), ("@source", meta.Source));

    private static MessageTemplate MapTemplate(MySqlDataReader r) => new()
    {
        Id = r.GetInt64("id"),
        OwnerUserId = r.GetInt64("owner_user_id"),
        DisplayName = r.GetString("display_name"),
        OccasionType = r.GetString("occasion_type"),
        MetaTemplateName = r.GetString("meta_template_name"),
        LanguageCode = r.GetString("language_code"),
        Category = r.GetString("category"),
        BodyText = r.GetString("body_text"),
        Variables = r.GetString("variables"),
        EmailSubject = NullableString(r, "email_subject"),
        Status = r.GetString("status")
    };

    private static ShopOccasionSetting MapSetting(MySqlDataReader r) => new()
    {
        OwnerUserId = r.GetInt64("owner_user_id"),
        OccasionType = r.GetString("occasion_type"),
        TemplateId = r.GetInt64("template_id"),
        SendWhatsApp = r.GetBoolean("send_whatsapp"),
        SendSms = r.GetBoolean("send_sms"),
        SendEmail = r.GetBoolean("send_email"),
        SendTime = r.GetTimeSpan(r.GetOrdinal("send_time")),
        OfferText = NullableString(r, "offer_text"),
        IsEnabled = r.GetBoolean("is_enabled")
    };

    private static SpecialOccasion MapOccasion(MySqlDataReader r) => new()
    {
        Id = r.GetInt64("id"),
        OwnerUserId = r.GetInt64("owner_user_id"),
        Title = r.GetString("title"),
        OccasionDate = r.GetDateTime("occasion_date"),
        RepeatsYearly = r.GetBoolean("repeats_yearly"),
        TemplateId = r.GetInt64("template_id"),
        SendWhatsApp = r.GetBoolean("send_whatsapp"),
        SendSms = r.GetBoolean("send_sms"),
        SendEmail = r.GetBoolean("send_email"),
        SendTime = r.GetTimeSpan(r.GetOrdinal("send_time")),
        OfferText = NullableString(r, "offer_text")
    };

    private static string? NullableString(MySqlDataReader r, string column)
    {
        var ordinal = r.GetOrdinal(column);
        return r.IsDBNull(ordinal) ? null : r.GetString(ordinal);
    }

    private async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, Func<MySqlDataReader, T> map, CancellationToken cancellationToken, params (string Name, object? Value)[] args)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
        {
            cmd.Parameters.AddWithValue(name, value);
        }

        var list = new List<T>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(map(reader));
        }

        return list;
    }

    private async Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] args)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
        {
            cmd.Parameters.AddWithValue(name, value);
        }

        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
