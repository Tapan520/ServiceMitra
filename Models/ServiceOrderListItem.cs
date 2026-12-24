namespace ServiceMitra.Models;

public sealed class ServiceOrderListItem
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public string ServiceTitle { get; set; } = string.Empty;
    public string? AssetType { get; set; }
    public string? AssetIdentifier { get; set; }
    public byte CurrentStageNo { get; set; }
    public string CurrentStageName => OrderStageCatalog.GetName(CurrentStageNo);
    public DateTime? ScheduledDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedUtc { get; set; }
}
