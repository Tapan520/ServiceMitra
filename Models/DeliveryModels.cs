namespace ServiceMitra.Models;

/// <summary>How a customer's agreement to offers can be collected.</summary>
public static class ConsentSources
{
    public static readonly string[] All = ["In person at the shop", "Paper form", "WhatsApp message", "Phone call", "Online form"];
    public const string CsvImport = "CSV import";
    public const string Withdrawn = "Withdrawn at the shop";
    public const string Stop = "Replied STOP on WhatsApp";
}

/// <summary>Kept with each logged message so that the report can resend it.</summary>
public sealed record MessageMeta(
    long? TemplateId,
    IReadOnlyList<string>? Parameters,
    bool Promotional,
    string? Subject = null,
    string? Source = null);

public sealed class DeliveryItem
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string MessageBody { get; set; } = string.Empty;
    /// <summary>sent, delivered, read or failed.</summary>
    public string Status { get; set; } = string.Empty;
    public string? Error { get; set; }
    public DateTime CreatedUtc { get; set; }
    public bool ResentAlready { get; set; }
    public bool CanResend { get; set; }
}

public sealed record DeliverySummary(long Total, long Delivered, long Read, long Failed)
{
    public long Sent => Total - Failed;
}

public sealed record DeliveryQuery(long OwnerUserId, DateTime FromUtc, DateTime ToUtc, string Channel, string Status);

public sealed class ResendItem
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string MessageBody { get; set; } = string.Empty;
    public required MessageMeta Meta { get; set; }
}

/// <summary>Messages a shop has used this month against its limit; a null limit is unlimited.</summary>
public sealed record ShopUsage(long? Limit, long Used)
{
    public bool Reached => Limit is { } limit && Used >= limit;
    public override string ToString() => Limit is { } limit ? $"{Used} of {limit}" : $"{Used} (no limit)";
}
