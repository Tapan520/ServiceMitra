using ServiceMitra.Models.Auth;

namespace ServiceMitra.Repositories;

public interface IUserAuthRepository
{
    Task<AppUserCredential?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<AppUserListItem?> GetUserByIdAsync(long userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUserListItem>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<long> CreateUserAsync(CreateAppUserRequest request, CancellationToken cancellationToken = default);
    Task SetUserActiveAsync(long userId, bool isActive, CancellationToken cancellationToken = default);
    Task SetUserApprovalStatusAsync(long userId, string approvalStatus, long? approvedByUserId, DateTime? approvedUtc, CancellationToken cancellationToken = default);
    Task UpdatePasswordHashAsync(long userId, string passwordHash, CancellationToken cancellationToken = default);
    Task UpdateUserProfileAsync(long userId, string fullName, string email, CancellationToken cancellationToken = default);
    Task<(int FromAddress, int Total)> CountRecentFailuresAsync(string email, string address, int minutes, CancellationToken cancellationToken = default);
    Task<int> CountAccessLogsAsync(AppUserAccessLogQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUserAccessLogItem>> GetAccessLogsAsync(AppUserAccessLogQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUserAccessLogItem>> GetAccessLogsForExportAsync(AppUserAccessLogQuery query, int maxRows = 10000, CancellationToken cancellationToken = default);
    Task<int> DeleteAccessLogsAsync(AppUserAccessLogQuery query, CancellationToken cancellationToken = default);
    Task AddAccessLogAsync(AppUserAccessLogWrite write, CancellationToken cancellationToken = default);
}
