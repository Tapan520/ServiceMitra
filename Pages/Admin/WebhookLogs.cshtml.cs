using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Admin;
using ServiceMitra.Repositories;

namespace ServiceMitra.Pages.Admin;

[Authorize(Policy = "AdminOrSuperAdmin")]
public sealed class WebhookLogsModel : PageModel
{
    private const int DefaultPageSize = 25;

    private readonly IReminderRepository _reminderRepository;

    public WebhookLogsModel(IReminderRepository reminderRepository)
    {
        _reminderRepository = reminderRepository;
    }

    public IReadOnlyList<WebhookDeliveryLogItem> Logs { get; private set; } = [];

    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; } = 1;

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Channel { get; set; } = "all";

    [BindProperty(SupportsGet = true)]
    public string Status { get; set; } = "all";

    [BindProperty(SupportsGet = true)]
    [DataType(DataType.Date)]
    public DateTime? FromDate { get; set; }

    [BindProperty(SupportsGet = true)]
    [DataType(DataType.Date)]
    public DateTime? ToDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = DefaultPageSize;

    public bool HasPreviousPage => PageNo > 1;
    public bool HasNextPage => PageNo < TotalPages;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var query = BuildQuery();

        TotalCount = await _reminderRepository.CountWebhookDeliveryLogsAsync(query, cancellationToken);
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)query.PageSize));

        if (query.Page > TotalPages)
        {
            query.Page = TotalPages;
            PageNo = TotalPages;
        }

        Logs = await _reminderRepository.GetWebhookDeliveryLogsAsync(query, cancellationToken);
    }

    public async Task<IActionResult> OnGetExportCsvAsync(CancellationToken cancellationToken)
    {
        var query = BuildQuery();
        var logs = await _reminderRepository.GetWebhookDeliveryLogsForExportAsync(query, cancellationToken);

        var csv = new StringBuilder();
        csv.AppendLine("Id,UpdatedUtc,CustomerName,Channel,Destination,Status,ProviderStatus,DeliveredUtc,ReadUtc,ProviderMessageId,Error");

        foreach (var log in logs)
        {
            csv.Append(EscapeCsv(log.Id.ToString())).Append(',')
               .Append(EscapeCsv(log.UpdatedUtc.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
               .Append(EscapeCsv(log.CustomerName)).Append(',')
               .Append(EscapeCsv(log.Channel)).Append(',')
               .Append(EscapeCsv(log.Destination)).Append(',')
               .Append(EscapeCsv(log.Status)).Append(',')
               .Append(EscapeCsv(log.ProviderStatus)).Append(',')
               .Append(EscapeCsv(log.DeliveredUtc?.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
               .Append(EscapeCsv(log.ReadUtc?.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
               .Append(EscapeCsv(log.ProviderMessageId)).Append(',')
               .Append(EscapeCsv(log.Error))
               .AppendLine();
        }

        var fileName = $"webhook-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv", fileName);
    }

    private WebhookDeliveryLogQuery BuildQuery()
    {
        var fromUtc = FromDate?.Date;
        var toUtc = ToDate?.Date;

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc > toUtc)
        {
            (fromUtc, toUtc) = (toUtc, fromUtc);
        }

        return new WebhookDeliveryLogQuery
        {
            Search = Normalize(Search),
            Channel = Normalize(Channel) ?? "all",
            Status = Normalize(Status) ?? "all",
            FromUtc = fromUtc,
            ToUtc = toUtc,
            Page = Math.Max(1, PageNo),
            PageSize = Math.Clamp(PageSize, 10, 100)
        };
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string EscapeCsv(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Contains('"'))
        {
            text = text.Replace("\"", "\"\"");
        }

        if (text.Contains(',') || text.Contains('\n') || text.Contains('\r') || text.Contains('"'))
        {
            return $"\"{text}\"";
        }

        return text;
    }
}
