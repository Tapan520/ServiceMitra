namespace ServiceMitra.Models;

public sealed class ServiceOrderStageHistoryItem
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public byte StageNo { get; set; }
    public string StageName => OrderStageCatalog.GetName(StageNo);
    public string? Remarks { get; set; }
    public DateTime ChangedUtc { get; set; }
}
