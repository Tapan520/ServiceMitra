using ServiceMitra.Data;
using ServiceMitra.Models.Admin;
using ServiceMitra.Security;

namespace ServiceMitra.Repositories;

public sealed class AdminPanelRepository : IAdminPanelRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public AdminPanelRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IntegrationSettings> GetIntegrationSettingsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT setting_key, setting_value
FROM system_settings;";

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var key = reader.GetString("setting_key");
            var value = reader.IsDBNull(reader.GetOrdinal("setting_value"))
                ? string.Empty
                : reader.GetString("setting_value");
            map[key] = value;
        }

        return new IntegrationSettings
        {
            WhatsAppUseConsoleStub = GetBool(map, "WhatsAppUseConsoleStub", true),
            WhatsAppBaseUrl = GetString(map, "WhatsAppBaseUrl"),
            WhatsAppApiVersion = GetString(map, "WhatsAppApiVersion"),
            WhatsAppPhoneNumberId = GetString(map, "WhatsAppPhoneNumberId"),
            WhatsAppAccessToken = GetString(map, "WhatsAppAccessToken"),
            WhatsAppWebhookVerifyToken = GetString(map, "WhatsAppWebhookVerifyToken"),
            WhatsAppAppSecret = GetString(map, "WhatsAppAppSecret"),
            EmailFromName = GetString(map, "EmailFromName"),
            EmailFromEmail = GetString(map, "EmailFromEmail"),
            EmailSmtpHost = GetString(map, "EmailSmtpHost"),
            EmailSmtpPort = GetInt(map, "EmailSmtpPort"),
            EmailSmtpUser = GetString(map, "EmailSmtpUser"),
            EmailSmtpPassword = GetString(map, "EmailSmtpPassword"),
            EmailUseSsl = GetNullableBool(map, "EmailUseSsl"),
            SmsUseConsoleStub = GetBool(map, "SmsUseConsoleStub", true),
            SmsProviderName = GetString(map, "SmsProviderName"),
            SmsBaseUrl = GetString(map, "SmsBaseUrl"),
            SmsAccountSid = GetString(map, "SmsAccountSid"),
            SmsAuthToken = GetString(map, "SmsAuthToken"),
            SmsFromNumber = GetString(map, "SmsFromNumber")
        };
    }

    public async Task SaveIntegrationSettingsAsync(IntegrationSettings settings, CancellationToken cancellationToken = default)
    {
        var values = new Dictionary<string, string?>
        {
            ["WhatsAppUseConsoleStub"] = settings.WhatsAppUseConsoleStub ? "true" : "false",
            ["WhatsAppBaseUrl"] = Normalize(settings.WhatsAppBaseUrl),
            ["WhatsAppApiVersion"] = Normalize(settings.WhatsAppApiVersion),
            ["WhatsAppPhoneNumberId"] = Normalize(settings.WhatsAppPhoneNumberId),
            ["WhatsAppAccessToken"] = Normalize(settings.WhatsAppAccessToken),
            ["WhatsAppWebhookVerifyToken"] = Normalize(settings.WhatsAppWebhookVerifyToken),
            ["WhatsAppAppSecret"] = Normalize(settings.WhatsAppAppSecret),
            ["EmailFromName"] = Normalize(settings.EmailFromName),
            ["EmailFromEmail"] = Normalize(settings.EmailFromEmail),
            ["EmailSmtpHost"] = Normalize(settings.EmailSmtpHost),
            ["EmailSmtpPort"] = settings.EmailSmtpPort?.ToString(),
            ["EmailSmtpUser"] = Normalize(settings.EmailSmtpUser),
            ["EmailSmtpPassword"] = Normalize(settings.EmailSmtpPassword),
            ["EmailUseSsl"] = settings.EmailUseSsl.HasValue ? (settings.EmailUseSsl.Value ? "true" : "false") : null,
            ["SmsUseConsoleStub"] = settings.SmsUseConsoleStub ? "true" : "false",
            ["SmsProviderName"] = Normalize(settings.SmsProviderName),
            ["SmsBaseUrl"] = Normalize(settings.SmsBaseUrl),
            ["SmsAccountSid"] = Normalize(settings.SmsAccountSid),
            ["SmsAuthToken"] = Normalize(settings.SmsAuthToken),
            ["SmsFromNumber"] = Normalize(settings.SmsFromNumber)
        };

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var item in values)
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
INSERT INTO system_settings (setting_key, setting_value)
VALUES (@key, @value)
ON DUPLICATE KEY UPDATE
setting_value = VALUES(setting_value),
updated_utc = CURRENT_TIMESTAMP;";
            cmd.Parameters.AddWithValue("@key", item.Key);
            cmd.Parameters.AddWithValue("@value", item.Value);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminUserOption>> GetAdminUsersAsync(CancellationToken cancellationToken = default)
    {
        return await GetUsersByRolesAsync([AppRoles.Admin, AppRoles.SuperAdmin], cancellationToken);
    }

    public async Task<IReadOnlyList<AdminUserOption>> GetShopOwnerUsersAsync(CancellationToken cancellationToken = default)
    {
        return await GetUsersByRolesAsync([AppRoles.ShopOwner], cancellationToken);
    }

    public async Task<IReadOnlyList<ShopItem>> GetShopsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT s.id,
       s.shop_name,
       s.admin_user_id,
       au.full_name AS admin_name,
       s.shop_owner_user_id,
       ou.full_name AS shop_owner_name,
       s.is_active,
       s.created_utc
FROM shops s
INNER JOIN app_users au ON au.id = s.admin_user_id
LEFT JOIN app_users ou ON ou.id = s.shop_owner_user_id
ORDER BY s.id DESC;";

        var result = new List<ShopItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var ownerOrdinal = reader.GetOrdinal("shop_owner_user_id");
            var ownerNameOrdinal = reader.GetOrdinal("shop_owner_name");

            result.Add(new ShopItem
            {
                Id = reader.GetInt64("id"),
                ShopName = reader.GetString("shop_name"),
                AdminUserId = reader.GetInt64("admin_user_id"),
                AdminName = reader.GetString("admin_name"),
                ShopOwnerUserId = reader.IsDBNull(ownerOrdinal) ? null : reader.GetInt64(ownerOrdinal),
                ShopOwnerName = reader.IsDBNull(ownerNameOrdinal) ? null : reader.GetString(ownerNameOrdinal),
                IsActive = reader.GetBoolean("is_active"),
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }

    public async Task<long> CreateShopAsync(string shopName, long adminUserId, long? shopOwnerUserId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO shops (shop_name, admin_user_id, shop_owner_user_id, is_active)
VALUES (@shopName, @adminUserId, @shopOwnerUserId, 1);
SELECT LAST_INSERT_ID();";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@shopName", shopName.Trim());
        cmd.Parameters.AddWithValue("@adminUserId", adminUserId);
        cmd.Parameters.AddWithValue("@shopOwnerUserId", shopOwnerUserId);

        var id = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(id);
    }

    public async Task RenameShopAsync(long shopId, string shopName, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE shops SET shop_name = @shopName WHERE id = @shopId;";
        cmd.Parameters.AddWithValue("@shopName", shopName);
        cmd.Parameters.AddWithValue("@shopId", shopId);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task AssignShopAdminAsync(long shopId, long adminUserId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
UPDATE shops
SET admin_user_id = @adminUserId
WHERE id = @shopId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@shopId", shopId);
        cmd.Parameters.AddWithValue("@adminUserId", adminUserId);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminPerformanceItem>> GetAdminPerformanceAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT a.id AS admin_user_id,
       a.full_name AS admin_name,
       COUNT(DISTINCT s.id) AS shop_count,
       COUNT(DISTINCT c.id) AS customer_count,
       COUNT(DISTINCT i.id) AS invoice_count,
       SUM(CASE WHEN rs.status = 'sent' THEN 1 ELSE 0 END) AS sent_reminder_count
FROM app_users a
LEFT JOIN shops s ON s.admin_user_id = a.id AND s.is_active = 1
LEFT JOIN customers c ON c.owner_user_id = s.shop_owner_user_id
LEFT JOIN service_invoices i ON i.customer_id = c.id
LEFT JOIN reminder_schedules rs ON rs.invoice_id = i.id
WHERE a.role_name IN ('Admin', 'SuperAdmin')
GROUP BY a.id, a.full_name
ORDER BY a.full_name;";

        var result = new List<AdminPerformanceItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new AdminPerformanceItem
            {
                AdminUserId = reader.GetInt64("admin_user_id"),
                AdminName = reader.GetString("admin_name"),
                ShopCount = reader.GetInt32("shop_count"),
                CustomerCount = reader.GetInt32("customer_count"),
                InvoiceCount = reader.GetInt32("invoice_count"),
                SentReminderCount = reader.IsDBNull(reader.GetOrdinal("sent_reminder_count")) ? 0 : reader.GetInt32("sent_reminder_count")
            });
        }

        return result;
    }

    private async Task<IReadOnlyList<AdminUserOption>> GetUsersByRolesAsync(string[] roles, CancellationToken cancellationToken)
    {
        var roleParams = roles.Select((_, index) => $"@role{index}").ToArray();
        var sql = $@"
SELECT id, full_name, email
FROM app_users
WHERE is_active = 1
  AND approval_status = 'Approved'
  AND role_name IN ({string.Join(", ", roleParams)})
ORDER BY full_name;";

        var result = new List<AdminUserOption>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        for (var i = 0; i < roles.Length; i++)
        {
            cmd.Parameters.AddWithValue($"@role{i}", roles[i]);
        }

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new AdminUserOption
            {
                Id = reader.GetInt64("id"),
                DisplayName = $"{reader.GetString("full_name")} ({reader.GetString("email")})"
            });
        }

        return result;
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? GetString(IDictionary<string, string> map, string key)
    {
        return map.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;
    }

    private static bool GetBool(IDictionary<string, string> map, string key, bool defaultValue)
    {
        if (!map.TryGetValue(key, out var value))
        {
            return defaultValue;
        }

        return bool.TryParse(value, out var parsed) ? parsed : defaultValue;
    }

    private static bool? GetNullableBool(IDictionary<string, string> map, string key)
    {
        if (!map.TryGetValue(key, out var value))
        {
            return null;
        }

        return bool.TryParse(value, out var parsed) ? parsed : null;
    }

    private static int? GetInt(IDictionary<string, string> map, string key)
    {
        if (!map.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return int.TryParse(value, out var parsed) ? parsed : null;
    }
}
