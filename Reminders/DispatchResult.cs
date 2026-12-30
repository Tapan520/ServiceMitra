using ServiceMitra.Models;

namespace ServiceMitra.Reminders;

public sealed class DispatchResult
{
    public bool Success { get; set; }
    public string Destination { get; set; } = string.Empty;
    public string MessageBody { get; set; } = string.Empty;
    public string? ProviderMessageId { get; set; }
    public string? Error { get; set; }
    public MessageMeta Meta { get; set; } = new(null, null, false);
}
