namespace ServiceMitra.Notifications;

public sealed class NotificationResult
{
    public bool Success { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? Error { get; set; }

    public static NotificationResult Ok(string providerMessageId) => new() { Success = true, ProviderMessageId = providerMessageId };
    public static NotificationResult Fail(string error) => new() { Success = false, Error = error };
}
