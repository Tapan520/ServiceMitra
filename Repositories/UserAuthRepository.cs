using ServiceMitra.Data;
using ServiceMitra.Models.Auth;
using ServiceMitra.Security;

namespace ServiceMitra.Repositories;

public sealed class UserAuthRepository : IUserAuthRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public UserAuthRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<AppUserCredential?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT id, full_name, email, password_hash, role_name, is_active, approval_status
FROM app_users
WHERE LOWER(email) = LOWER(@email)
LIMIT 1;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@email", email.Trim());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new AppUserCredential
        {
            Id = reader.GetInt64("id"),
            FullName = reader.GetString("full_name"),
            Email = reader.GetString("email"),
            PasswordHash = reader.GetString("password_hash"),
            RoleName = reader.GetString("role_name"),
            IsActive = reader.GetBoolean("is_active"),
            ApprovalStatus = reader.GetString("approval_status")
        };
    }

    public async Task<AppUserListItem?> GetUserByIdAsync(long userId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT id, full_name, email, role_name, is_active, approval_status, approved_by_user_id, approved_utc, created_utc
FROM app_users
WHERE id = @userId
LIMIT 1;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var approvedByOrdinal = reader.GetOrdinal("approved_by_user_id");
        var approvedUtcOrdinal = reader.GetOrdinal("approved_utc");

        return new AppUserListItem
        {
            Id = reader.GetInt64("id"),
            FullName = reader.GetString("full_name"),
            Email = reader.GetString("email"),
            RoleName = reader.GetString("role_name"),
            IsActive = reader.GetBoolean("is_active"),
            ApprovalStatus = reader.GetString("approval_status"),
            ApprovedByUserId = reader.IsDBNull(approvedByOrdinal) ? null : reader.GetInt64(approvedByOrdinal),
            ApprovedUtc = reader.IsDBNull(approvedUtcOrdinal) ? null : reader.GetDateTime(approvedUtcOrdinal),
            CreatedUtc = reader.GetDateTime("created_utc")
        };
    }

    public async Task<IReadOnlyList<AppUserListItem>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT id, full_name, email, role_name, is_active, approval_status, approved_by_user_id, approved_utc, created_utc
FROM app_users
ORDER BY id;";

        var result = new List<AppUserListItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var approvedByOrdinal = reader.GetOrdinal("approved_by_user_id");
            var approvedUtcOrdinal = reader.GetOrdinal("approved_utc");

            result.Add(new AppUserListItem
            {
                Id = reader.GetInt64("id"),
                FullName = reader.GetString("full_name"),
                Email = reader.GetString("email"),
                RoleName = reader.GetString("role_name"),
                IsActive = reader.GetBoolean("is_active"),
                ApprovalStatus = reader.GetString("approval_status"),
                ApprovedByUserId = reader.IsDBNull(approvedByOrdinal) ? null : reader.GetInt64(approvedByOrdinal),
                ApprovedUtc = reader.IsDBNull(approvedUtcOrdinal) ? null : reader.GetDateTime(approvedUtcOrdinal),
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }

    public async Task<long> CreateUserAsync(CreateAppUserRequest request, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO app_users (full_name, email, password_hash, role_name, is_active, approval_status, approved_by_user_id, approved_utc)
VALUES (@fullName, @email, @passwordHash, @roleName, @isActive, @approvalStatus, @approvedByUserId, @approvedUtc);
SELECT LAST_INSERT_ID();";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@fullName", request.FullName.Trim());
        command.Parameters.AddWithValue("@email", request.Email.Trim().ToLowerInvariant());
        command.Parameters.AddWithValue("@passwordHash", request.PasswordHash);
        command.Parameters.AddWithValue("@roleName", request.RoleName);
        command.Parameters.AddWithValue("@isActive", request.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("@approvalStatus", string.IsNullOrWhiteSpace(request.ApprovalStatus)
            ? UserApprovalStatuses.Approved
            : request.ApprovalStatus.Trim());
        command.Parameters.AddWithValue("@approvedByUserId", request.ApprovedByUserId);
        command.Parameters.AddWithValue("@approvedUtc", request.ApprovedUtc);

        var id = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(id);
    }

    public async Task SetUserActiveAsync(long userId, bool isActive, CancellationToken cancellationToken = default)
    {
        const string sql = @"
UPDATE app_users
SET is_active = @isActive
WHERE id = @userId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@isActive", isActive ? 1 : 0);
        command.Parameters.AddWithValue("@userId", userId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SetUserApprovalStatusAsync(long userId, string approvalStatus, long? approvedByUserId, DateTime? approvedUtc, CancellationToken cancellationToken = default)
    {
        const string sql = @"
UPDATE app_users
SET approval_status = @approvalStatus,
    approved_by_user_id = @approvedByUserId,
    approved_utc = @approvedUtc
WHERE id = @userId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@approvalStatus", approvalStatus);
        command.Parameters.AddWithValue("@approvedByUserId", approvedByUserId);
        command.Parameters.AddWithValue("@approvedUtc", approvedUtc);
        command.Parameters.AddWithValue("@userId", userId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> CountAccessLogsAsync(AppUserAccessLogQuery query, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        var whereClause = ApplyAccessLogFilters(command, query);
        command.CommandText = $@"
SELECT COUNT(1)
FROM app_user_access_logs
{whereClause};";

        var count = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(count);
    }

    public async Task<IReadOnlyList<AppUserAccessLogItem>> GetAccessLogsAsync(AppUserAccessLogQuery query, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 5, 200);
        var offset = (page - 1) * pageSize;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        var whereClause = ApplyAccessLogFilters(command, query);
        command.CommandText = $@"
SELECT id, user_id, email, event_type, is_success, message, ip_address, user_agent, created_utc
FROM app_user_access_logs
{whereClause}
ORDER BY id DESC
LIMIT @limit OFFSET @offset;";
        command.Parameters.AddWithValue("@limit", pageSize);
        command.Parameters.AddWithValue("@offset", offset);

        return await ReadAccessLogsAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<AppUserAccessLogItem>> GetAccessLogsForExportAsync(AppUserAccessLogQuery query, int maxRows = 10000, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        var whereClause = ApplyAccessLogFilters(command, query);
        command.CommandText = $@"
SELECT id, user_id, email, event_type, is_success, message, ip_address, user_agent, created_utc
FROM app_user_access_logs
{whereClause}
ORDER BY id DESC
LIMIT @maxRows;";
        command.Parameters.AddWithValue("@maxRows", Math.Clamp(maxRows, 1, 100000));

        return await ReadAccessLogsAsync(command, cancellationToken);
    }

    public async Task UpdatePasswordHashAsync(long userId, string passwordHash, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_users SET password_hash = @passwordHash WHERE id = @userId;";
        command.Parameters.AddWithValue("@passwordHash", passwordHash);
        command.Parameters.AddWithValue("@userId", userId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task UpdateUserProfileAsync(long userId, string fullName, string email, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_users SET full_name = @fullName, email = @email WHERE id = @userId;";
        command.Parameters.AddWithValue("@fullName", fullName);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@userId", userId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<(int FromAddress, int Total)> CountRecentFailuresAsync(
        string email,
        string address,
        int minutes,
        CancellationToken cancellationToken = default)
    {
        // A successful login, password change or reset by an Admin starts the count again.
        const string sql = @"
SELECT CAST(COALESCE(SUM(CASE WHEN ip_address = @address THEN 1 ELSE 0 END), 0) AS SIGNED) AS from_address,
       COUNT(1) AS total
FROM app_user_access_logs
WHERE email = @email
  AND is_success = 0
  AND event_type IN ('Login', 'PasswordChange')
  AND created_utc > DATE_SUB(NOW(), INTERVAL @minutes MINUTE)
  AND id > COALESCE((SELECT MAX(id) FROM app_user_access_logs
                     WHERE email = @email AND is_success = 1
                       AND event_type IN ('Login', 'PasswordChange', 'OwnerUpdated')), 0);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@email", email.Trim());
        command.Parameters.AddWithValue("@address", address);
        command.Parameters.AddWithValue("@minutes", minutes);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return ((int)reader.GetInt64("from_address"), (int)reader.GetInt64("total"));
    }

    public async Task<int> DeleteAccessLogsAsync(AppUserAccessLogQuery query, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        var whereClause = ApplyAccessLogFilters(command, query);
        command.CommandText = $@"
DELETE FROM app_user_access_logs
{whereClause};";

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task AddAccessLogAsync(AppUserAccessLogWrite write, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO app_user_access_logs (user_id, email, event_type, is_success, message, ip_address, user_agent)
VALUES (@userId, @email, @eventType, @isSuccess, @message, @ipAddress, @userAgent);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@userId", write.UserId);
        command.Parameters.AddWithValue("@email", Normalize(write.Email));
        command.Parameters.AddWithValue("@eventType", write.EventType);
        command.Parameters.AddWithValue("@isSuccess", write.IsSuccess ? 1 : 0);
        command.Parameters.AddWithValue("@message", Normalize(write.Message));
        command.Parameters.AddWithValue("@ipAddress", Normalize(write.IpAddress));
        command.Parameters.AddWithValue("@userAgent", Normalize(write.UserAgent));

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string ApplyAccessLogFilters(MySqlConnector.MySqlCommand command, AppUserAccessLogQuery query)
    {
        var conditions = new List<string>();

        var search = Normalize(query.Search);
        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add("(email LIKE @search OR event_type LIKE @search OR message LIKE @search OR ip_address LIKE @search)");
            command.Parameters.AddWithValue("@search", $"%{search}%");
        }

        var eventType = Normalize(query.EventType);
        if (!string.IsNullOrWhiteSpace(eventType))
        {
            conditions.Add("event_type = @eventType");
            command.Parameters.AddWithValue("@eventType", eventType);
        }

        if (query.IsSuccess.HasValue)
        {
            conditions.Add("is_success = @isSuccess");
            command.Parameters.AddWithValue("@isSuccess", query.IsSuccess.Value ? 1 : 0);
        }

        if (query.FromUtc.HasValue)
        {
            conditions.Add("created_utc >= @fromUtc");
            command.Parameters.AddWithValue("@fromUtc", query.FromUtc.Value);
        }

        if (query.ToUtc.HasValue)
        {
            conditions.Add("created_utc < @toUtcExclusive");
            command.Parameters.AddWithValue("@toUtcExclusive", query.ToUtc.Value.Date.AddDays(1));
        }

        return conditions.Count == 0 ? string.Empty : $"WHERE {string.Join(" AND ", conditions)}";
    }

    private static async Task<IReadOnlyList<AppUserAccessLogItem>> ReadAccessLogsAsync(MySqlConnector.MySqlCommand command, CancellationToken cancellationToken)
    {
        var result = new List<AppUserAccessLogItem>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var userIdOrdinal = reader.GetOrdinal("user_id");
            var emailOrdinal = reader.GetOrdinal("email");
            var messageOrdinal = reader.GetOrdinal("message");
            var ipOrdinal = reader.GetOrdinal("ip_address");
            var agentOrdinal = reader.GetOrdinal("user_agent");

            result.Add(new AppUserAccessLogItem
            {
                Id = reader.GetInt64("id"),
                UserId = reader.IsDBNull(userIdOrdinal) ? null : reader.GetInt64(userIdOrdinal),
                Email = reader.IsDBNull(emailOrdinal) ? null : reader.GetString(emailOrdinal),
                EventType = reader.GetString("event_type"),
                IsSuccess = reader.GetBoolean("is_success"),
                Message = reader.IsDBNull(messageOrdinal) ? null : reader.GetString(messageOrdinal),
                IpAddress = reader.IsDBNull(ipOrdinal) ? null : reader.GetString(ipOrdinal),
                UserAgent = reader.IsDBNull(agentOrdinal) ? null : reader.GetString(agentOrdinal),
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }
}
