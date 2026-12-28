namespace ServiceMitra.Models;

public static class OccasionTypes
{
    public const string Service = "service";
    public const string Birthday = "birthday";
    public const string Anniversary = "anniversary";
    public const string Festival = "festival";
    public const string Offer = "offer";
    public const string Bill = "bill";

    public static readonly string[] All = [Service, Bill, Birthday, Anniversary, Festival, Offer];

    /// <summary>Types a shop can send or schedule from the Send Messages page.</summary>
    public static readonly string[] Broadcast = [Offer, Festival, Birthday, Anniversary];
}

public static class TemplateStatuses
{
    public const string Draft = "Draft";
    public const string Approved = "Approved";
    public const string Disabled = "Disabled";

    public static readonly string[] All = [Draft, Approved, Disabled];
}

public sealed class MessageTemplate
{
    public long Id { get; set; }
    /// <summary>Shop owner whose WhatsApp account holds the template; 0 is the platform.</summary>
    public long OwnerUserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string OccasionType { get; set; } = OccasionTypes.Service;
    /// <summary>Template name exactly as registered in Meta WhatsApp Manager.</summary>
    public string MetaTemplateName { get; set; } = string.Empty;
    public string LanguageCode { get; set; } = "en";
    public string Category { get; set; } = "MARKETING";
    /// <summary>Body with {{1}}, {{2}}... placeholders, same text as approved by Meta.</summary>
    public string BodyText { get; set; } = string.Empty;
    /// <summary>Comma separated tokens; the first fills {{1}}, the second {{2}}, and so on.</summary>
    public string Variables { get; set; } = string.Empty;
    public string? EmailSubject { get; set; }
    public string Status { get; set; } = TemplateStatuses.Draft;

    public IReadOnlyList<string> VariableList =>
        Variables.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed class ShopOccasionSetting
{
    public long OwnerUserId { get; set; }
    public string OccasionType { get; set; } = string.Empty;
    public long TemplateId { get; set; }
    public bool SendWhatsApp { get; set; } = true;
    public bool SendSms { get; set; }
    public bool SendEmail { get; set; }
    public TimeSpan SendTime { get; set; } = new(10, 0, 0);
    public string? OfferText { get; set; }
    public bool IsEnabled { get; set; }
}

public sealed class SpecialOccasion
{
    public long Id { get; set; }
    public long OwnerUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime OccasionDate { get; set; }
    public bool RepeatsYearly { get; set; }
    public long TemplateId { get; set; }
    public bool SendWhatsApp { get; set; } = true;
    public bool SendSms { get; set; }
    public bool SendEmail { get; set; }
    public TimeSpan SendTime { get; set; } = new(10, 0, 0);
    public string? OfferText { get; set; }
}
