namespace ServiceMitra.Models;

public sealed class DashboardSummary
{
    public int TotalCustomers { get; set; }
    public int TotalInvoices { get; set; }
    public int PendingReminders { get; set; }
    public int SentReminders { get; set; }
    public int FailedReminders { get; set; }
}
