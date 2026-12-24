namespace ServiceMitra.Models;

public sealed class ScheduledMessageListItem
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Channel { get; set; } = "whatsapp";
    public string Frequency { get; set; } = "once";
    public DateTime NextRunUtc { get; set; }
    public DateTime? LastSentUtc { get; set; }
    public bool IsActive { get; set; }
    public string? LastError { get; set; }
}
