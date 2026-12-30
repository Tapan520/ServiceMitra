using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Messaging;

/// <summary>A shop's own messages: sent, delivered, read and failed. Admins use the Message Log.</summary>
[Authorize(Roles = AppRoles.ShopOwner)]
public sealed class ReportModel : PageModel
{
    private const int PageSize = 25;

    private readonly IMessageControlRepository _control;
    private readonly IMessageResender _resender;
    private readonly IMessageGate _gate;
    private readonly TimeZoneInfo _timeZone;

    public ReportModel(IMessageControlRepository control, IMessageResender resender, IMessageGate gate, IOptions<MessagingOptions> options)
    {
        _control = control;
        _resender = resender;
        _gate = gate;
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
    }

    [BindProperty(SupportsGet = true)]
    public DateTime? From { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? To { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Channel { get; set; } = "all";

    [BindProperty(SupportsGet = true)]
    public string Status { get; set; } = "all";

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    public int TotalPages { get; private set; } = 1;
    public DeliverySummary Summary { get; private set; } = new(0, 0, 0, 0);
    public ShopUsage Usage { get; private set; } = new(null, 0);
    public IReadOnlyList<DeliveryItem> Items { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public DateTime ToShopTime(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var today = ToShopTime(DateTime.UtcNow).Date;
        To = (To ?? today).Date;
        From = (From ?? To.Value.AddDays(-29)).Date;
        if (From > To)
        {
            (From, To) = (To, From);
        }

        var query = new DeliveryQuery(Owner, ToUtc(From.Value), ToUtc(To.Value.AddDays(1)),
            Channel is "whatsapp" or "sms" or "email" ? Channel : "all",
            Status is "sent" or "delivered" or "read" or "failed" ? Status : "all");

        Summary = await _control.GetDeliverySummaryAsync(query, cancellationToken);
        TotalPages = Math.Max(1, (int)Math.Ceiling(await _control.CountDeliveriesAsync(query, cancellationToken) / (double)PageSize));
        PageNo = Math.Clamp(PageNo, 1, TotalPages);
        Items = await _control.GetDeliveriesAsync(query, (PageNo - 1) * PageSize, PageSize, cancellationToken);
        Usage = await _control.GetUsageAsync(Owner, _gate.CurrentPeriod, cancellationToken);
    }

    public async Task<IActionResult> OnPostResendAsync(long id, CancellationToken cancellationToken)
    {
        var result = await _resender.ResendAsync(id, Owner, cancellationToken);
        if (result.Success)
        {
            StatusMessage = "Message sent again.";
        }
        else
        {
            ErrorMessage = $"Not sent: {result.Error}";
        }

        return RedirectToPage(new { From = From?.ToString("yyyy-MM-dd"), To = To?.ToString("yyyy-MM-dd"), Channel, Status, PageNo });
    }

    private long Owner => User.UserId() ?? 0;

    private DateTime ToUtc(DateTime shopTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(shopTime, DateTimeKind.Unspecified), _timeZone);
}
