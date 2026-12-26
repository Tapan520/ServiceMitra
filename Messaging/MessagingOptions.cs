namespace ServiceMitra.Messaging;

public sealed class MessagingOptions
{
    /// <summary>Time zone used to decide "today" and the send time for occasions.</summary>
    public string TimeZone { get; set; } = "Asia/Kolkata";
}
