namespace ServiceMitra.Models;

public sealed class InvoiceListItem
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
