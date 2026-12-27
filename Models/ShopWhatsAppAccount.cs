namespace ServiceMitra.Models;

public sealed class ShopWhatsAppAccount
{
    public long OwnerUserId { get; set; }
    public string PhoneNumberId { get; set; } = string.Empty;
    public string BusinessAccountId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string? AppSecret { get; set; }
    public string? DisplayNumber { get; set; }
    public string? VerifiedName { get; set; }
    public string? QualityRating { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime LastCheckedUtc { get; set; }
}

public sealed record ShopRef(long OwnerUserId, string Name);
