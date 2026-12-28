namespace ServiceMitra.Models;

public sealed class ScheduledMessageDueItem
{
    public long Id { get; set; }
    public long OwnerUserId { get; set; }
    public long? TemplateId { get; set; }
    public string? OfferText { get; set; }
    public string? ServiceType { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? WhatsAppNumber { get; set; }
    public string? Email { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Channel { get; set; } = "whatsapp";
    public string? Subject { get; set; }
    public string MessageBody { get; set; } = string.Empty;
    public string Frequency { get; set; } = "once";
    public DateTime NextRunUtc { get; set; }
    public DateTime? EndUtc { get; set; }
}
