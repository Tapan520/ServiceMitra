namespace ServiceMitra.Models;

public sealed class InboundWhatsAppMessage
{
    public string? ProviderMessageId { get; set; }
    public string? WaId { get; set; }
    public string? FromNumber { get; set; }
    public string? ProfileName { get; set; }
    public string MessageType { get; set; } = "text";
    public string? MessageText { get; set; }
    public DateTime? MessageUtc { get; set; }
}
