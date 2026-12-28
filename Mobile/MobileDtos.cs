namespace ServiceMitra.Mobile;

public sealed class MobileCustomerDto
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? WhatsAppNumber { get; set; }
    public string? Email { get; set; }
    public string? ServiceType { get; set; }
    public string? Interests { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public DateTime? AnniversaryDate { get; set; }
}

public sealed class CreateMobileCustomerRequest
{
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? WhatsAppNumber { get; set; }
    public string? Email { get; set; }
    public string? ServiceType { get; set; }
    public string? Interests { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public DateTime? AnniversaryDate { get; set; }
}

public sealed class MobileInvoiceDto
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? BillNumber { get; set; }
    public decimal Amount { get; set; }
    public DateTime ServiceDate { get; set; }
    public DateTime? NextServiceDate { get; set; }
    public string? Notes { get; set; }
}

public sealed class MobileOrderDto
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public string ServiceTitle { get; set; } = string.Empty;
    public string? AssetType { get; set; }
    public string? AssetIdentifier { get; set; }
    public byte CurrentStageNo { get; set; }
    public string CurrentStageName { get; set; } = string.Empty;
    public DateTime? ScheduledDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class CreateMobileOrderRequest
{
    public long CustomerId { get; set; }
    public string? OrderNumber { get; set; }
    public string ServiceTitle { get; set; } = string.Empty;
    public string? AssetType { get; set; }
    public string? AssetIdentifier { get; set; }
    public DateTime? ScheduledDate { get; set; }
    public string? Notes { get; set; }
}

public sealed class UpdateMobileOrderStageRequest
{
    public byte StageNo { get; set; }
    public string? Remarks { get; set; }
}

public sealed class SendGreetingRequest
{
    public long CustomerId { get; set; }
    public string Channel { get; set; } = "whatsapp";
    public string Message { get; set; } = string.Empty;
    public string? Subject { get; set; }
}

public sealed class CreateMobileInvoiceRequest
{
    public long CustomerId { get; set; }
    public string? BillNumber { get; set; }
    public decimal Amount { get; set; }
    public DateTime ServiceDate { get; set; }
    public DateTime? NextServiceDate { get; set; }
    public int ReminderDaysBefore { get; set; } = 7;
    public string ReminderChannel { get; set; } = "whatsapp";
    public bool SendBillNow { get; set; }
    public string BillChannel { get; set; } = "whatsapp";
    public string? BillMessage { get; set; }
    public string? Notes { get; set; }
}
