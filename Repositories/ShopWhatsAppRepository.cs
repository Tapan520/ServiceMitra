using Microsoft.AspNetCore.DataProtection;
using MySqlConnector;
using ServiceMitra.Data;
using ServiceMitra.Models;
using ServiceMitra.Security;

namespace ServiceMitra.Repositories;

/// <summary>Per-shop WhatsApp credentials. Token and app secret are encrypted at rest.</summary>
public sealed class ShopWhatsAppRepository : IShopWhatsAppRepository
{
    private const string Columns =
        "owner_user_id, phone_number_id, business_account_id, access_token_enc, app_secret_enc, display_number, verified_name, quality_rating, is_active, last_checked_utc, provider, webhook_key";

    private readonly IMySqlConnectionFactory _connectionFactory;
    private readonly IDataProtector _protector;
    private readonly ILogger<ShopWhatsAppRepository> _logger;

    public ShopWhatsAppRepository(IMySqlConnectionFactory connectionFactory, IDataProtectionProvider protection, ILogger<ShopWhatsAppRepository> logger)
    {
        _connectionFactory = connectionFactory;
        _protector = protection.CreateProtector("ShopWhatsApp.Secrets.v1");
        _logger = logger;
    }

    public async Task<IReadOnlyList<ShopRef>> GetShopsAsync(long? adminUserId, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT u.id, CONCAT(COALESCE(s.shop_name, u.full_name), ' (', u.email, ')') AS name
FROM app_users u
LEFT JOIN shops s ON s.shop_owner_user_id = u.id
WHERE u.role_name = @role AND u.is_active = 1 AND u.approval_status = 'Approved'";
        if (adminUserId.HasValue)
        {
            cmd.CommandText += " AND s.admin_user_id = @admin";
            cmd.Parameters.AddWithValue("@admin", adminUserId.Value);
        }
        cmd.CommandText += " ORDER BY name;";
        cmd.Parameters.AddWithValue("@role", AppRoles.ShopOwner);

        var list = new List<ShopRef>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(new ShopRef(reader.GetInt64("id"), reader.GetString("name")));
        }

        return list;
    }

    public Task<ShopWhatsAppAccount?> GetAsync(long ownerUserId, CancellationToken cancellationToken = default) =>
        FindAsync("owner_user_id = @value", ownerUserId, cancellationToken);

    public Task<ShopWhatsAppAccount?> GetByPhoneNumberIdAsync(string phoneNumberId, CancellationToken cancellationToken = default) =>
        FindAsync("phone_number_id = @value", phoneNumberId, cancellationToken);

    public Task<ShopWhatsAppAccount?> GetByWebhookKeyAsync(string webhookKey, CancellationToken cancellationToken = default) =>
        FindAsync("webhook_key = @value", webhookKey, cancellationToken);

    public async Task<bool> IsUsedByAnotherShopAsync(long ownerUserId, string phoneNumberId, string businessAccountId, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"SELECT COUNT(1) FROM shop_whatsapp_accounts
WHERE owner_user_id <> @owner AND (phone_number_id = @phone OR business_account_id = @waba);";
        cmd.Parameters.AddWithValue("@owner", ownerUserId);
        cmd.Parameters.AddWithValue("@phone", phoneNumberId);
        cmd.Parameters.AddWithValue("@waba", businessAccountId);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken)) > 0;
    }

    public async Task SaveAsync(ShopWhatsAppAccount a, long? updatedByUserId, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO shop_whatsapp_accounts (owner_user_id, phone_number_id, business_account_id, access_token_enc, app_secret_enc, display_number, verified_name, quality_rating, is_active, last_checked_utc, updated_by_user_id, provider, webhook_key)
VALUES (@owner, @phone, @waba, @token, @secret, @display, @name, @quality, @active, @checked, @by, @provider, @hook)
ON DUPLICATE KEY UPDATE phone_number_id = @phone, business_account_id = @waba, access_token_enc = @token, app_secret_enc = @secret,
    display_number = @display, verified_name = @name, quality_rating = @quality, is_active = @active, last_checked_utc = @checked, updated_by_user_id = @by, provider = @provider, webhook_key = @hook;";
        cmd.Parameters.AddWithValue("@owner", a.OwnerUserId);
        cmd.Parameters.AddWithValue("@phone", a.PhoneNumberId);
        cmd.Parameters.AddWithValue("@waba", a.BusinessAccountId);
        cmd.Parameters.AddWithValue("@token", _protector.Protect(a.AccessToken));
        cmd.Parameters.AddWithValue("@secret", string.IsNullOrEmpty(a.AppSecret) ? null : _protector.Protect(a.AppSecret));
        cmd.Parameters.AddWithValue("@display", a.DisplayNumber);
        cmd.Parameters.AddWithValue("@name", a.VerifiedName);
        cmd.Parameters.AddWithValue("@quality", a.QualityRating);
        cmd.Parameters.AddWithValue("@active", a.IsActive);
        cmd.Parameters.AddWithValue("@checked", a.LastCheckedUtc);
        cmd.Parameters.AddWithValue("@by", updatedByUserId);
        cmd.Parameters.AddWithValue("@provider", a.Provider);
        cmd.Parameters.AddWithValue("@hook", a.WebhookKey);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<ShopWhatsAppAccount?> FindAsync(string where, object value, CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT {Columns} FROM shop_whatsapp_accounts WHERE {where};";
        cmd.Parameters.AddWithValue("@value", value);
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

        return new ShopWhatsAppAccount
        {
            OwnerUserId = reader.GetInt64("owner_user_id"),
            PhoneNumberId = reader.GetString("phone_number_id"),
            BusinessAccountId = reader.GetString("business_account_id"),
            AccessToken = Unprotect(Text("access_token_enc")),
            AppSecret = Unprotect(Text("app_secret_enc")),
            DisplayNumber = Text("display_number"),
            VerifiedName = Text("verified_name"),
            QualityRating = Text("quality_rating"),
            IsActive = reader.GetBoolean("is_active"),
            LastCheckedUtc = reader.GetDateTime("last_checked_utc"),
            Provider = reader.GetString("provider"),
            WebhookKey = Text("webhook_key")
        };
    }

    // An unreadable value (lost or changed key files) comes back empty so sends fail with a clear message.
    private string Unprotect(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        try
        {
            return _protector.Unprotect(value);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            _logger.LogError(ex, "A shop WhatsApp secret could not be decrypted. Check DataProtection:KeysPath.");
            return string.Empty;
        }
    }
}
