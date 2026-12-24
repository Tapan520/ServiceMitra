namespace ServiceMitra.Models.Admin;

public sealed class IntegrationSettings
{
    public string? ExternalApiBaseUrl { get; set; }
    public string? ExternalApiToken { get; set; }

    public bool WhatsAppUseConsoleStub { get; set; } = true;
    public string? WhatsAppBaseUrl { get; set; }
    public string? WhatsAppApiVersion { get; set; }
    public string? WhatsAppPhoneNumberId { get; set; }
    public string? WhatsAppAccessToken { get; set; }
    public string? WhatsAppWebhookVerifyToken { get; set; }
    public string? WhatsAppAppSecret { get; set; }

    public string? EmailFromName { get; set; }
    public string? EmailFromEmail { get; set; }
    public string? EmailSmtpHost { get; set; }
    public int? EmailSmtpPort { get; set; }
    public string? EmailSmtpUser { get; set; }
    public string? EmailSmtpPassword { get; set; }
    public bool? EmailUseSsl { get; set; }

    public bool SmsUseConsoleStub { get; set; } = true;
    public string? SmsProviderName { get; set; }
    public string? SmsBaseUrl { get; set; }
    public string? SmsAccountSid { get; set; }
    public string? SmsAuthToken { get; set; }
    public string? SmsFromNumber { get; set; }
}

public sealed class WhatsAppInboundMessageLogItem
{
    public long Id { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? WaId { get; set; }
    public string? FromNumber { get; set; }
    public string? ProfileName { get; set; }
    public string MessageType { get; set; } = "text";
    public string? MessageText { get; set; }
    public DateTime? MessageUtc { get; set; }
    public string? RawPayload { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class ShopItem
{
    public long Id { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public long AdminUserId { get; set; }
    public string AdminName { get; set; } = string.Empty;
    public long? ShopOwnerUserId { get; set; }
    public string? ShopOwnerName { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class AdminUserOption
{
    public long Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class AdminPerformanceItem
{
    public long AdminUserId { get; set; }
    public string AdminName { get; set; } = string.Empty;
    public int ShopCount { get; set; }
    public int CustomerCount { get; set; }
    public int InvoiceCount { get; set; }
    public int SentReminderCount { get; set; }
}

public sealed class WebhookDeliveryLogItem
{
    public long Id { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string? Destination { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ProviderStatus { get; set; }
    public string? ProviderMessageId { get; set; }
    public DateTime? DeliveredUtc { get; set; }
    public DateTime? ReadUtc { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
}

public sealed class WebhookDeliveryLogQuery
{
    public string? Search { get; set; }
    public string? Channel { get; set; }
    public string? Status { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
