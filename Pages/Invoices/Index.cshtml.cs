using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using ServiceMitra.Models;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Invoices;

public sealed class IndexModel : PageModel
{
    private const int DefaultPageSize = 10;
    private readonly ICustomerRepository _customerRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICustomerMessageService _messageService;

    public IndexModel(ICustomerRepository customerRepository, IInvoiceRepository invoiceRepository, ICustomerMessageService messageService)
    {
        _customerRepository = customerRepository;
        _invoiceRepository = invoiceRepository;
        _messageService = messageService;
    }

    public IReadOnlyList<InvoiceListItem> Invoices { get; private set; } = [];
    public List<SelectListItem> CustomerOptions { get; private set; } = [];
    public int PageNumber { get; private set; } = 1;
    public int PageSize { get; } = DefaultPageSize;
    public int TotalItems { get; private set; }
    public int TotalPages { get; private set; }

    [FromQuery(Name = "page")]
    [BindProperty(SupportsGet = true)]
    public int RequestedPage { get; set; } = 1;

    [BindProperty]
    public InvoiceInput Input { get; set; } = new()
    {
        ServiceDate = DateTime.Today,
        ReminderDaysBefore = 7,
        ReminderChannel = "whatsapp",
        BillChannel = "whatsapp"
    };

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        Input.ReminderChannel = string.IsNullOrWhiteSpace(Input.ReminderChannel)
            ? "whatsapp"
            : Input.ReminderChannel.Trim().ToLowerInvariant();

        Input.BillChannel = string.IsNullOrWhiteSpace(Input.BillChannel)
            ? Input.ReminderChannel
            : Input.BillChannel.Trim().ToLowerInvariant();

        if (Input.ReminderChannel is not ("whatsapp" or "email" or "sms"))
        {
            ModelState.AddModelError("Input.ReminderChannel", "Reminder channel must be WhatsApp, Email or SMS.");
        }

        if (Input.SendBillNow && Input.BillChannel is not ("whatsapp" or "email" or "sms"))
        {
            ModelState.AddModelError("Input.BillChannel", "Bill channel must be WhatsApp, Email or SMS.");
        }

        if (Input.NextServiceDate.HasValue && Input.NextServiceDate.Value.Date < Input.ServiceDate.Date)
        {
            ModelState.AddModelError("Input.NextServiceDate", "Next service date cannot be before service date.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        long invoiceId;
        try
        {
            invoiceId = await _invoiceRepository.CreateAsync(
                Input.CustomerId,
                Normalize(Input.BillNumber),
                Input.Amount,
                Input.ServiceDate,
                Input.NextServiceDate,
                Normalize(Input.Notes),
                Input.ReminderDaysBefore,
                Input.ReminderChannel,
                CurrentOwnerUserId,
                cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError("Input.CustomerId", ex.Message);
            await LoadAsync(cancellationToken);
            return Page();
        }

        if (Input.SendBillNow)
        {
            var customer = await _customerRepository.GetByIdAsync(Input.CustomerId, CurrentOwnerUserId, cancellationToken);
            if (customer is not null)
            {
                var subject = "Service Bill";
                var message = string.IsNullOrWhiteSpace(Input.BillMessage)
                    ? BuildBillMessage(customer.FullName, Input.BillNumber, Input.Amount, Input.ServiceDate)
                    : Input.BillMessage.Trim();

                await _messageService.SendAsync(customer, Input.BillChannel, subject, message, cancellationToken);
            }
        }

        StatusMessage = $"Invoice #{invoiceId} saved and reminder scheduled.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var customers = await _customerRepository.GetAllAsync(CurrentOwnerUserId, cancellationToken);
        CustomerOptions = customers
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToList();

        var allInvoices = await _invoiceRepository.GetRecentAsync(2000, CurrentOwnerUserId, cancellationToken);
        TotalItems = allInvoices.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        PageNumber = Math.Clamp(RequestedPage <= 0 ? 1 : RequestedPage, 1, TotalPages);

        Invoices = allInvoices
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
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

    private static string BuildBillMessage(string customerName, string? billNumber, decimal amount, DateTime serviceDate)
    {
        var billText = string.IsNullOrWhiteSpace(billNumber) ? "N/A" : billNumber.Trim();
        return $"Hi {customerName}, your service bill is generated. Bill No: {billText}, Amount: {amount:0.00}, Service Date: {serviceDate:dd MMM yyyy}. Thank you.";
    }

    public sealed class InvoiceInput
    {
        [Display(Name = "Customer")]
        [Range(1, long.MaxValue)]
        public long CustomerId { get; set; }

        [StringLength(60)]
        [Display(Name = "Bill Number")]
        public string? BillNumber { get; set; }

        [Range(typeof(decimal), "0.01", "999999999")]
        public decimal Amount { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Service Date")]
        public DateTime ServiceDate { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Next Service Date")]
        public DateTime? NextServiceDate { get; set; }

        [Range(0, 365)]
        [Display(Name = "Reminder Days Before")]
        public int ReminderDaysBefore { get; set; }

        [Required]
        [Display(Name = "Reminder Channel")]
        public string ReminderChannel { get; set; } = "whatsapp";

        [Display(Name = "Send Bill Now")]
        public bool SendBillNow { get; set; }

        [Display(Name = "Bill Channel")]
        public string BillChannel { get; set; } = "whatsapp";

        [StringLength(500)]
        [Display(Name = "Custom Bill Message")]
        public string? BillMessage { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }
    }
}
