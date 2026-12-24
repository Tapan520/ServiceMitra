namespace ServiceMitra.Models.Admin;

public sealed class RoleItem
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class ProviderItem
{
    public long Id { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; }
}

public sealed class UserAdminListItem
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? ProviderName { get; set; }
    public string Roles { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class SubscriptionAdminListItem
{
    public long Id { get; set; }
    public long ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public sealed class PaymentAdminListItem
{
    public long Id { get; set; }
    public long ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public long? SubscriptionId { get; set; }
    public string? SubscriptionPlanName { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public DateTime PaymentDate { get; set; }
    public string? Method { get; set; }
    public string? ReferenceNo { get; set; }
    public string Status { get; set; } = "paid";
}

public sealed class UserActivationItem
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? ProviderName { get; set; }
    public bool IsActive { get; set; }
}

public sealed class ProviderActivationItem
{
    public long Id { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public bool IsActive { get; set; }
}
