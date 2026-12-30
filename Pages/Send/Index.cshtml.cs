using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Send;

public sealed class IndexModel : PageModel
{
    private const int PageSize = 10;
    private readonly ICustomerRepository _customers;
    private readonly IScheduledMessageRepository _schedules;
    private readonly IMessagingRepository _messaging;
    private readonly TimeZoneInfo _timeZone;

    private readonly IMessageControlRepository _control;
    private readonly IMessageGate _gate;

    /// <summary>This month's messages against the shop's limit; null for admins.</summary>
    public ShopUsage? Usage { get; private set; }

    public IndexModel(ICustomerRepository customers, IScheduledMessageRepository schedules, IMessagingRepository messaging, IOptions<MessagingOptions> options, IMessageControlRepository control, IMessageGate gate)
    {
        _control = control;
        _gate = gate;
        _customers = customers;
        _schedules = schedules;
        _messaging = messaging;
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
    }

    public IReadOnlyList<MessageTemplate> Templates { get; private set; } = [];
    public IReadOnlyList<Customer> Customers { get; private set; } = [];
    public IReadOnlyList<string> Interests { get; private set; } = [];
    public IReadOnlyList<ScheduledMessageListItem> Schedules { get; private set; } = [];
    public int PageNumber { get; private set; } = 1;
    public int TotalPages { get; private set; } = 1;

    [FromQuery(Name = "page")]
    [BindProperty(SupportsGet = true)]
    public int RequestedPage { get; set; } = 1;

    [BindProperty]
    public SendInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public DateTime ToShopTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);

    public async Task OnGetAsync(CancellationToken cancellationToken) => await LoadAsync(cancellationToken);

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);

        var template = Templates.FirstOrDefault(t => t.Id == Input.TemplateId);
        if (template is null)
        {
            ModelState.AddModelError(string.Empty, "Select an approved message.");
        }
        else
        {
            if (template.VariableList.Contains("offer") && string.IsNullOrWhiteSpace(Input.OfferText))
            {
                ModelState.AddModelError(string.Empty, "This message needs the offer or price text.");
            }

            if (template.VariableList.Contains("occasion_name") && string.IsNullOrWhiteSpace(Input.Title))
            {
                ModelState.AddModelError(string.Empty, "This message needs a title, such as the festival or product name.");
            }
        }

        if (Input.Channel is not ("whatsapp" or "sms" or "email") || Input.Frequency is not ("once" or "weekly" or "monthly"))
        {
            ModelState.AddModelError(string.Empty, "Invalid channel or repeat option.");
        }

        var startUtc = Input.SendAt is { } at ? ToUtc(at) : DateTime.UtcNow;
        DateTime? endUtc = Input.EndAt is { } end ? ToUtc(end) : null;
        if (endUtc <= startUtc)
        {
            ModelState.AddModelError(string.Empty, "End time must be after the send time.");
        }

        var audience = Input.Audience switch
        {
            "all" => Customers,
            "interest" => Customers.Where(c => SplitInterests(c).Contains(Input.Interest ?? string.Empty, StringComparer.OrdinalIgnoreCase)).ToList(),
            _ => Customers.Where(c => Input.SelectedCustomerIds.Contains(c.Id)).ToList()
        };

        // Skip those who cannot receive it on this channel.
        var reachable = audience.Where(c => c.MarketingConsent && Input.Channel switch
        {
            "email" => !string.IsNullOrWhiteSpace(c.Email),
            "sms" => !string.IsNullOrWhiteSpace(c.PhoneNumber),
            _ => !c.WhatsAppOptOut && !string.IsNullOrWhiteSpace(c.WhatsAppNumber)
        }).Select(c => c.Id).ToList();

        if (reachable.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "No customer in this selection can receive the message. Offers go only to customers who agreed to receive them.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var count = await _schedules.CreateAsync(
            string.IsNullOrWhiteSpace(Input.Title) ? template!.DisplayName : Input.Title.Trim(),
            Input.Channel,
            template!.EmailSubject,
            template.BodyText,
            template.Id,
            string.IsNullOrWhiteSpace(Input.OfferText) ? null : Input.OfferText.Trim(),
            Input.Frequency,
            startUtc,
            endUtc,
            reachable,
            OwnerUserId,
            cancellationToken);

        var skipped = audience.Count - reachable.Count;
        StatusMessage = $"{(Input.SendAt is null ? "Sending" : "Scheduled")} to {count} customer(s)."
            + (skipped > 0 ? $" {skipped} skipped (no consent, no contact detail or opted out)." : string.Empty);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPauseAsync(long id, CancellationToken cancellationToken)
    {
        StatusMessage = await _schedules.PauseAsync(id, OwnerUserId, cancellationToken) ? "Paused." : "Not found.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResumeAsync(long id, CancellationToken cancellationToken)
    {
        StatusMessage = await _schedules.ResumeAsync(id, OwnerUserId, cancellationToken) ? "Resumed." : "Not found.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(long id, CancellationToken cancellationToken)
    {
        StatusMessage = await _schedules.DeleteAsync(id, OwnerUserId, cancellationToken) ? "Deleted." : "Not found.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Templates = (await _messaging.GetTemplatesAsync(OwnerUserId ?? 0, cancellationToken))
            .Where(t => t.Status == TemplateStatuses.Approved && OccasionTypes.Broadcast.Contains(t.OccasionType))
            .ToList();

        // Admins send from the platform account, so only to customers without a shop.
        var all = await _customers.GetAllAsync(OwnerUserId, cancellationToken);
        Customers = OwnerUserId is null ? all.Where(c => c.OwnerUserId is null).ToList() : all;
        Interests = Customers.SelectMany(SplitInterests).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();

        if (OwnerUserId is { } owner)
        {
            Usage = await _control.GetUsageAsync(owner, _gate.CurrentPeriod, cancellationToken);
        }

        var schedules = await _schedules.GetRecentAsync(2000, OwnerUserId, cancellationToken);
        TotalPages = Math.Max(1, (int)Math.Ceiling(schedules.Count / (double)PageSize));
        PageNumber = Math.Clamp(RequestedPage, 1, TotalPages);
        Schedules = schedules.Skip((PageNumber - 1) * PageSize).Take(PageSize).ToList();
    }

    private static string[] SplitInterests(Customer customer) =>
        (customer.Interests ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private DateTime ToUtc(DateTime shopTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(shopTime, DateTimeKind.Unspecified), _timeZone);

    private long? OwnerUserId => User.IsInRole(AppRoles.ShopOwner) ? User.UserId() ?? 0 : null;

    public sealed class SendInput
    {
        public long TemplateId { get; set; }

        [StringLength(120)]
        public string? Title { get; set; }

        [StringLength(200)]
        public string? OfferText { get; set; }

        public string Channel { get; set; } = "whatsapp";
        public string Audience { get; set; } = "all";
        public string? Interest { get; set; }
        public List<long> SelectedCustomerIds { get; set; } = [];
        public DateTime? SendAt { get; set; }
        public string Frequency { get; set; } = "once";
        public DateTime? EndAt { get; set; }
    }
}
