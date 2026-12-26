using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Campaigns;

public sealed class IndexModel : PageModel
{
    private const int DefaultPageSize = 10;
    private readonly ICustomerRepository _customerRepository;
    private readonly IScheduledMessageRepository _scheduledMessageRepository;

    public IndexModel(ICustomerRepository customerRepository, IScheduledMessageRepository scheduledMessageRepository)
    {
        _customerRepository = customerRepository;
        _scheduledMessageRepository = scheduledMessageRepository;
    }

    public IReadOnlyList<Customer> Customers { get; private set; } = [];
    public IReadOnlyList<ScheduledMessageListItem> Schedules { get; private set; } = [];
    public int PageNumber { get; private set; } = 1;
    public int PageSize { get; } = DefaultPageSize;
    public int TotalItems { get; private set; }
    public int TotalPages { get; private set; }

    [FromQuery(Name = "page")]
    [BindProperty(SupportsGet = true)]
    public int RequestedPage { get; set; } = 1;

    [BindProperty]
    public CampaignInput Input { get; set; } = new()
    {
        Channel = "whatsapp",
        Frequency = "once",
        StartAtLocal = DateTime.Now.AddMinutes(5)
    };

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        Input.Channel = string.IsNullOrWhiteSpace(Input.Channel)
            ? "whatsapp"
            : Input.Channel.Trim().ToLowerInvariant();

        Input.Frequency = string.IsNullOrWhiteSpace(Input.Frequency)
            ? "once"
            : Input.Frequency.Trim().ToLowerInvariant();

        if (Input.Channel is not ("whatsapp" or "sms" or "email"))
        {
            ModelState.AddModelError("Input.Channel", "Channel must be WhatsApp, SMS or Email.");
        }

        if (Input.Frequency is not ("once" or "daily" or "weekly"))
        {
            ModelState.AddModelError("Input.Frequency", "Frequency must be Once, Daily or Weekly.");
        }

        if (Input.SelectedCustomerIds is null || Input.SelectedCustomerIds.Count == 0)
        {
            ModelState.AddModelError("Input.SelectedCustomerIds", "Select at least one customer.");
        }

        if (Input.EndAtLocal.HasValue && Input.EndAtLocal.Value <= Input.StartAtLocal)
        {
            ModelState.AddModelError("Input.EndAtLocal", "End time must be after start time.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        var startUtc = ToUtc(Input.StartAtLocal);
        DateTime? endUtc = Input.EndAtLocal.HasValue ? ToUtc(Input.EndAtLocal.Value) : null;

        var title = string.IsNullOrWhiteSpace(Input.Title)
            ? "Service Offer"
            : Input.Title.Trim();

        var subject = string.IsNullOrWhiteSpace(Input.Subject)
            ? null
            : Input.Subject.Trim();

        var createdCount = await _scheduledMessageRepository.CreateAsync(
            title,
            Input.Channel,
            subject,
            Input.Message.Trim(),
            Input.Frequency,
            startUtc,
            endUtc,
            Input.SelectedCustomerIds,
            CurrentOwnerUserId,
            cancellationToken);

        StatusMessage = $"Scheduled {createdCount} message(s).";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPauseAsync(long id, CancellationToken cancellationToken)
    {
        var updated = await _scheduledMessageRepository.PauseAsync(id, CurrentOwnerUserId, cancellationToken);
        StatusMessage = updated ? "Schedule paused." : "Schedule not found.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResumeAsync(long id, CancellationToken cancellationToken)
    {
        var updated = await _scheduledMessageRepository.ResumeAsync(id, CurrentOwnerUserId, cancellationToken);
        StatusMessage = updated ? "Schedule resumed." : "Schedule not found.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(long id, CancellationToken cancellationToken)
    {
        var deleted = await _scheduledMessageRepository.DeleteAsync(id, CurrentOwnerUserId, cancellationToken);
        StatusMessage = deleted ? "Schedule deleted." : "Schedule not found.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Customers = await _customerRepository.GetAllAsync(CurrentOwnerUserId, cancellationToken);
        var allSchedules = await _scheduledMessageRepository.GetRecentAsync(2000, CurrentOwnerUserId, cancellationToken);
        TotalItems = allSchedules.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        PageNumber = Math.Clamp(RequestedPage <= 0 ? 1 : RequestedPage, 1, TotalPages);

        Schedules = allSchedules
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }

    private static DateTime ToUtc(DateTime localDateTime)
    {
        var unspecified = DateTime.SpecifyKind(localDateTime, DateTimeKind.Local);
        return unspecified.ToUniversalTime();
    }

    private long? CurrentOwnerUserId => IsOwnerScopedRole ? CurrentUserId : null;

    private bool IsOwnerScopedRole => User.IsInRole(AppRoles.ShopOwner) || User.IsInRole(AppRoles.Customer);

    private long? CurrentUserId
    {
        get
        {
            var raw = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return long.TryParse(raw, out var value) ? value : null;
        }
    }

    public sealed class CampaignInput
    {
        [StringLength(150)]
        [Display(Name = "Campaign Title")]
        public string? Title { get; set; }

        [Required]
        [Display(Name = "Channel")]
        public string Channel { get; set; } = "whatsapp";

        [StringLength(200)]
        [Display(Name = "Subject (Email)")]
        public string? Subject { get; set; }

        [Required]
        [StringLength(1000)]
        [Display(Name = "Message")]
        public string Message { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Frequency")]
        public string Frequency { get; set; } = "once";

        [Display(Name = "Start At (Local)")]
        [DataType(DataType.DateTime)]
        public DateTime StartAtLocal { get; set; }

        [Display(Name = "End At (Optional, Local)")]
        [DataType(DataType.DateTime)]
        public DateTime? EndAtLocal { get; set; }

        [Display(Name = "Customers")]
        public List<long> SelectedCustomerIds { get; set; } = [];
    }
}
