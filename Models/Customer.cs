namespace ServiceMitra.Models;

public sealed class Customer
{
    public long Id { get; set; }
    public long? OwnerUserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? WhatsAppNumber { get; set; }
    public string? Email { get; set; }
    public string? ServiceType { get; set; }
    /// <summary>Comma separated, used to target offers.</summary>
    public string? Interests { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public DateTime? AnniversaryDate { get; set; }
    public bool WhatsAppOptOut { get; set; }
    /// <summary>Agreed to receive offers and greetings. Bills and service reminders do not need it.</summary>
    public bool MarketingConsent { get; set; }
    public DateTime? MarketingConsentUtc { get; set; }
    public string? MarketingConsentSource { get; set; }
    public DateTime CreatedUtc { get; set; }
}
