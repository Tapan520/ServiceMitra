using ServiceMitra.Data;
using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public sealed class CustomerRepository : ICustomerRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public CustomerRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<Customer>> GetAllAsync(long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
SELECT id, owner_user_id, full_name, phone_number, whatsapp_number, email, service_type, interests, date_of_birth, anniversary_date, whatsapp_opt_out, marketing_consent, marketing_consent_utc, marketing_consent_source, created_utc
FROM customers";

        if (ownerUserId.HasValue)
        {
            sql += "\nWHERE owner_user_id = @ownerUserId";
        }

        sql += "\nORDER BY id DESC;";

        var result = new List<Customer>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        if (ownerUserId.HasValue)
        {
            cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
        }

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var phoneOrdinal = reader.GetOrdinal("phone_number");
            var whatsappOrdinal = reader.GetOrdinal("whatsapp_number");
            var emailOrdinal = reader.GetOrdinal("email");
            var serviceTypeOrdinal = reader.GetOrdinal("service_type");
            var ownerOrdinal = reader.GetOrdinal("owner_user_id");

            result.Add(new Customer
            {
                Id = reader.GetInt64("id"),
                OwnerUserId = reader.IsDBNull(ownerOrdinal) ? null : reader.GetInt64(ownerOrdinal),
                FullName = reader.GetString("full_name"),
                PhoneNumber = reader.IsDBNull(phoneOrdinal) ? null : reader.GetString(phoneOrdinal),
                WhatsAppNumber = reader.IsDBNull(whatsappOrdinal) ? null : reader.GetString(whatsappOrdinal),
                Email = reader.IsDBNull(emailOrdinal) ? null : reader.GetString(emailOrdinal),
                ServiceType = reader.IsDBNull(serviceTypeOrdinal) ? null : reader.GetString(serviceTypeOrdinal),
                Interests = reader.IsDBNull(reader.GetOrdinal("interests")) ? null : reader.GetString("interests"),
                DateOfBirth = ReadDate(reader, "date_of_birth"),
                AnniversaryDate = ReadDate(reader, "anniversary_date"),
                WhatsAppOptOut = reader.GetBoolean("whatsapp_opt_out"),
                MarketingConsent = reader.GetBoolean("marketing_consent"),
                MarketingConsentUtc = ReadDate(reader, "marketing_consent_utc"),
                MarketingConsentSource = reader.IsDBNull(reader.GetOrdinal("marketing_consent_source")) ? null : reader.GetString("marketing_consent_source"),
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }

    public async Task<Customer?> GetByIdAsync(long id, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
SELECT id, owner_user_id, full_name, phone_number, whatsapp_number, email, service_type, interests, date_of_birth, anniversary_date, whatsapp_opt_out, marketing_consent, marketing_consent_utc, marketing_consent_source, created_utc
FROM customers
WHERE id = @id";

        if (ownerUserId.HasValue)
        {
            sql += "\n  AND owner_user_id = @ownerUserId";
        }

        sql += ";";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", id);
        if (ownerUserId.HasValue)
        {
            cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
        }

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var phoneOrdinal = reader.GetOrdinal("phone_number");
        var whatsappOrdinal = reader.GetOrdinal("whatsapp_number");
        var emailOrdinal = reader.GetOrdinal("email");
        var serviceTypeOrdinal = reader.GetOrdinal("service_type");
        var ownerOrdinal = reader.GetOrdinal("owner_user_id");

        return new Customer
        {
            Id = reader.GetInt64("id"),
            OwnerUserId = reader.IsDBNull(ownerOrdinal) ? null : reader.GetInt64(ownerOrdinal),
            FullName = reader.GetString("full_name"),
            PhoneNumber = reader.IsDBNull(phoneOrdinal) ? null : reader.GetString(phoneOrdinal),
            WhatsAppNumber = reader.IsDBNull(whatsappOrdinal) ? null : reader.GetString(whatsappOrdinal),
            Email = reader.IsDBNull(emailOrdinal) ? null : reader.GetString(emailOrdinal),
            ServiceType = reader.IsDBNull(serviceTypeOrdinal) ? null : reader.GetString(serviceTypeOrdinal),
            Interests = reader.IsDBNull(reader.GetOrdinal("interests")) ? null : reader.GetString("interests"),
            DateOfBirth = ReadDate(reader, "date_of_birth"),
            AnniversaryDate = ReadDate(reader, "anniversary_date"),
            WhatsAppOptOut = reader.GetBoolean("whatsapp_opt_out"),
            MarketingConsent = reader.GetBoolean("marketing_consent"),
            MarketingConsentUtc = ReadDate(reader, "marketing_consent_utc"),
            MarketingConsentSource = reader.IsDBNull(reader.GetOrdinal("marketing_consent_source")) ? null : reader.GetString("marketing_consent_source"),
            CreatedUtc = reader.GetDateTime("created_utc")
        };
    }

    public async Task<long> CreateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO customers (owner_user_id, full_name, phone_number, whatsapp_number, email, service_type, date_of_birth, anniversary_date, whatsapp_opt_out, interests)
VALUES (@ownerUserId, @fullName, @phoneNumber, @whatsAppNumber, @email, @serviceType, @dateOfBirth, @anniversaryDate, @optOut, @interests);
SELECT LAST_INSERT_ID();";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId ?? customer.OwnerUserId);
        cmd.Parameters.AddWithValue("@fullName", customer.FullName);
        cmd.Parameters.AddWithValue("@phoneNumber", customer.PhoneNumber);
        cmd.Parameters.AddWithValue("@whatsAppNumber", customer.WhatsAppNumber);
        cmd.Parameters.AddWithValue("@email", customer.Email);
        cmd.Parameters.AddWithValue("@serviceType", customer.ServiceType);
        cmd.Parameters.AddWithValue("@dateOfBirth", customer.DateOfBirth?.Date);
        cmd.Parameters.AddWithValue("@anniversaryDate", customer.AnniversaryDate?.Date);
        cmd.Parameters.AddWithValue("@optOut", customer.WhatsAppOptOut);
        cmd.Parameters.AddWithValue("@interests", customer.Interests);

        var id = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(id);
    }

    public async Task UpdateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
UPDATE customers
SET full_name = @fullName,
    phone_number = @phoneNumber,
    whatsapp_number = @whatsAppNumber,
    email = @email,
    service_type = @serviceType,
    date_of_birth = @dateOfBirth,
    anniversary_date = @anniversaryDate,
    whatsapp_opt_out = @optOut,
    interests = @interests
WHERE id = @id";

        if (ownerUserId.HasValue)
        {
            sql += "\n  AND owner_user_id = @ownerUserId";
        }

        sql += ";";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", customer.Id);
        if (ownerUserId.HasValue)
        {
            cmd.Parameters.AddWithValue("@ownerUserId", ownerUserId.Value);
        }
        cmd.Parameters.AddWithValue("@fullName", customer.FullName);
        cmd.Parameters.AddWithValue("@phoneNumber", customer.PhoneNumber);
        cmd.Parameters.AddWithValue("@whatsAppNumber", customer.WhatsAppNumber);
        cmd.Parameters.AddWithValue("@email", customer.Email);
        cmd.Parameters.AddWithValue("@serviceType", customer.ServiceType);
        cmd.Parameters.AddWithValue("@dateOfBirth", customer.DateOfBirth?.Date);
        cmd.Parameters.AddWithValue("@anniversaryDate", customer.AnniversaryDate?.Date);
        cmd.Parameters.AddWithValue("@optOut", customer.WhatsAppOptOut);
        cmd.Parameters.AddWithValue("@interests", customer.Interests);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> OptOutWhatsAppAsync(long ownerUserId, string fromNumber, CancellationToken cancellationToken = default)
    {
        // Also matches numbers saved without the 91 country code.
        // STOP also withdraws consent to offers.
        const string sql = @"
INSERT INTO customer_consent_log (customer_id, consented, source)
SELECT id, 0, @source FROM customers
WHERE marketing_consent = 1 AND whatsapp_number IS NOT NULL
  AND COALESCE(owner_user_id, 0) = @owner
  AND @number IN (REPLACE(REPLACE(whatsapp_number, '+', ''), ' ', ''),
                  CONCAT('91', REPLACE(REPLACE(whatsapp_number, '+', ''), ' ', '')));

UPDATE customers
SET whatsapp_opt_out = 1,
    marketing_consent_utc = IF(marketing_consent = 1, UTC_TIMESTAMP(), marketing_consent_utc),
    marketing_consent_source = IF(marketing_consent = 1, @source, marketing_consent_source),
    marketing_consent = 0
WHERE whatsapp_number IS NOT NULL
  AND COALESCE(owner_user_id, 0) = @owner
  AND @number IN (REPLACE(REPLACE(whatsapp_number, '+', ''), ' ', ''),
                  CONCAT('91', REPLACE(REPLACE(whatsapp_number, '+', ''), ' ', '')));";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@owner", ownerUserId);
        cmd.Parameters.AddWithValue("@source", ConsentSources.Stop);
        cmd.Parameters.AddWithValue("@number", fromNumber.Replace(" ", string.Empty).Replace("+", string.Empty));
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> SetConsentAsync(IReadOnlyCollection<long> customerIds, bool consented, string source, long? changedByUserId, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var changed = 0;
        foreach (var id in customerIds)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE customers
SET marketing_consent = @consented, marketing_consent_utc = UTC_TIMESTAMP(), marketing_consent_source = @source
WHERE id = @id AND marketing_consent <> @consented"
                + (ownerUserId.HasValue ? " AND owner_user_id = @owner;" : ";");
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@consented", consented);
            cmd.Parameters.AddWithValue("@source", source);
            if (ownerUserId.HasValue)
            {
                cmd.Parameters.AddWithValue("@owner", ownerUserId.Value);
            }

            if (await cmd.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                continue;
            }

            await using var log = connection.CreateCommand();
            log.CommandText = "INSERT INTO customer_consent_log (customer_id, consented, source, changed_by_user_id) VALUES (@id, @consented, @source, @user);";
            log.Parameters.AddWithValue("@id", id);
            log.Parameters.AddWithValue("@consented", consented);
            log.Parameters.AddWithValue("@source", source);
            log.Parameters.AddWithValue("@user", changedByUserId);
            await log.ExecuteNonQueryAsync(cancellationToken);
            changed++;
        }

        return changed;
    }

    public async Task<(int Bills, int Orders, int Messages)> CountRecordsAsync(long customerId, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        async Task<int> Count(string table)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {table} WHERE customer_id = @id;";
            cmd.Parameters.AddWithValue("@id", customerId);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
        }

        return (await Count("service_invoices"), await Count("service_orders"), await Count("outbound_messages"));
    }

    public async Task<bool> DeleteAsync(long customerId, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        if (await GetByIdAsync(customerId, ownerUserId, cancellationToken) is null)
        {
            return false;
        }

        // Children first, because of the foreign keys.
        string[] statements =
        [
            "DELETE FROM outbound_messages WHERE customer_id = @id OR schedule_id IN (SELECT id FROM reminder_schedules WHERE customer_id = @id OR invoice_id IN (SELECT id FROM service_invoices WHERE customer_id = @id));",
            "DELETE FROM reminder_schedules WHERE customer_id = @id OR invoice_id IN (SELECT id FROM service_invoices WHERE customer_id = @id);",
            "DELETE FROM scheduled_message_logs WHERE customer_id = @id OR schedule_id IN (SELECT id FROM scheduled_messages WHERE customer_id = @id);",
            "DELETE FROM scheduled_messages WHERE customer_id = @id;",
            "DELETE FROM occasion_dispatch_log WHERE customer_id = @id;",
            "DELETE FROM inbound_whatsapp_messages WHERE customer_id = @id;",
            "DELETE FROM customer_consent_log WHERE customer_id = @id;",
            "DELETE FROM service_order_stage_history WHERE order_id IN (SELECT id FROM service_orders WHERE customer_id = @id);",
            "DELETE FROM service_orders WHERE customer_id = @id;",
            "DELETE FROM service_invoices WHERE customer_id = @id;",
            "DELETE FROM customers WHERE id = @id;"
        ];

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var sql in statements)
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@id", customerId);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return true;
    }

    private static DateTime? ReadDate(MySqlConnector.MySqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }
}
