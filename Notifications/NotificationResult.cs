namespace ServiceMitra.Notifications;

public sealed class NotificationResult
{
    public bool Success { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? Error { get; set; }
    /// <summary>Not sent because of consent, opt-out or the monthly limit, so there is no point retrying.</summary>
    public bool Blocked { get; set; }

    public static NotificationResult Ok(string providerMessageId) => new() { Success = true, ProviderMessageId = providerMessageId };
    public static NotificationResult Fail(string error) => new() { Success = false, Error = error };
    public static NotificationResult Block(string reason) => new() { Success = false, Error = reason, Blocked = true };
}
