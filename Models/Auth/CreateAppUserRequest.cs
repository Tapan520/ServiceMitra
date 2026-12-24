namespace ServiceMitra.Models.Auth;

public sealed class CreateAppUserRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public string ApprovalStatus { get; set; } = string.Empty;
    public long? ApprovedByUserId { get; set; }
    public DateTime? ApprovedUtc { get; set; }
}
