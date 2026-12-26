namespace ServiceMitra.Models;

public sealed class ReminderDueItem
{
    public long ScheduleId { get; set; }
    public long CustomerId { get; set; }
    public long InvoiceId { get; set; }
    public string Channel { get; set; } = "whatsapp";
    public string TemplateKey { get; set; } = "next-service";
    public string CustomerName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? WhatsAppNumber { get; set; }
    public string? Email { get; set; }
    public DateTime? NextServiceDate { get; set; }
    public long OwnerUserId { get; set; }
    public string? ServiceType { get; set; }
    public bool WhatsAppOptOut { get; set; }
}
