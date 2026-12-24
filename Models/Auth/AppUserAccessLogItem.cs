namespace ServiceMitra.Models.Auth;

public sealed class AppUserAccessLogItem
{
    public long Id { get; set; }
    public long? UserId { get; set; }
    public string? Email { get; set; }
    public string EventType { get; set; } = string.Empty;
    public bool IsSuccess { get; set; }
    public string? Message { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedUtc { get; set; }
}
