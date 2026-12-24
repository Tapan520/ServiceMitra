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
SELECT id, owner_user_id, full_name, phone_number, whatsapp_number, email, service_type, created_utc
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
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }

    public async Task<Customer?> GetByIdAsync(long id, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        var sql = @"
SELECT id, owner_user_id, full_name, phone_number, whatsapp_number, email, service_type, created_utc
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
            CreatedUtc = reader.GetDateTime("created_utc")
        };
    }

    public async Task<long> CreateAsync(Customer customer, long? ownerUserId = null, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO customers (owner_user_id, full_name, phone_number, whatsapp_number, email, service_type)
VALUES (@ownerUserId, @fullName, @phoneNumber, @whatsAppNumber, @email, @serviceType);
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
    service_type = @serviceType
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

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
