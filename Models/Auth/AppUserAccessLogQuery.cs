namespace ServiceMitra.Models.Auth;

public sealed class AppUserAccessLogQuery
{
    public string? Search { get; set; }
    public string? EventType { get; set; }
    public bool? IsSuccess { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
