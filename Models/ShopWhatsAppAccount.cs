namespace ServiceMitra.Models;

public static class WhatsAppProviders
{
    public const string Meta = "meta";
    /// <summary>AOC Portal: PhoneNumberId holds the From number and AccessToken the API key.</summary>
    public const string Aoc = "aoc";
}

public sealed class ShopWhatsAppAccount
{
    public long OwnerUserId { get; set; }
    public string Provider { get; set; } = WhatsAppProviders.Meta;
    public bool IsAoc => Provider == WhatsAppProviders.Aoc;
    /// <summary>Secret part of an AOC shop's webhook address, because AOC does not sign its calls.</summary>
    public string? WebhookKey { get; set; }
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
