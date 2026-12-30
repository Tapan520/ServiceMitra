using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Customers;

public sealed class IndexModel : PageModel
{
    private const int DefaultPageSize = 10;
    private readonly ICustomerRepository _customerRepository;

    public IndexModel(ICustomerRepository customerRepository)
    {
        _customerRepository = customerRepository;
    }

    public IReadOnlyList<Customer> Customers { get; private set; } = [];
    public int PageNumber { get; private set; } = 1;
    public int PageSize { get; } = DefaultPageSize;
    public int TotalItems { get; private set; }
    public int TotalPages { get; private set; }

    [FromQuery(Name = "page")]
    [BindProperty(SupportsGet = true)]
    public int RequestedPage { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public string? CustomerSort { get; set; } = "name";

    [BindProperty(SupportsGet = true)]
    public string? CustomerSortDir { get; set; } = "asc";

    [BindProperty]
    public CustomerInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    /// <summary>Only a shop may record consent for its whole list at once.</summary>
    public bool CanApplyToAll => CurrentOwnerUserId is not null;

    public async Task<IActionResult> OnPostConsentAsync(List<long> selectedIds, string? consentSource, bool confirmed, bool applyToAll, CancellationToken cancellationToken)
    {
        if (!confirmed || !ConsentSources.All.Contains(consentSource))
        {
            ErrorMessage = "Choose how the customers agreed and tick the confirmation.";
            return RedirectToPage();
        }

        IReadOnlyCollection<long> ids = selectedIds;
        if (applyToAll && CanApplyToAll)
        {
            // Those who replied STOP are left out.
            ids = (await _customerRepository.GetAllAsync(CurrentOwnerUserId, cancellationToken))
                .Where(x => !x.WhatsAppOptOut)
                .Select(x => x.Id)
                .ToList();
        }

        var changed = await _customerRepository.SetConsentAsync(ids, true, consentSource!, User.UserId(), CurrentOwnerUserId, cancellationToken);
        StatusMessage = $"Consent recorded for {changed} customer(s).";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        if (Input.MarketingConsent && !ConsentSources.All.Contains(Input.ConsentSource))
        {
            ModelState.AddModelError(string.Empty, "Choose how the customer agreed to receive offers.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        var customer = new Customer
        {
            FullName = Input.FullName.Trim(),
            PhoneNumber = Normalize(Input.PhoneNumber),
            WhatsAppNumber = Normalize(Input.WhatsAppNumber),
            Email = Normalize(Input.Email),
            ServiceType = Normalize(Input.ServiceType),
            Interests = Normalize(Input.Interests),
            DateOfBirth = Input.DateOfBirth,
            AnniversaryDate = Input.AnniversaryDate,
            WhatsAppOptOut = Input.WhatsAppOptOut
        };

        var id = await _customerRepository.CreateAsync(customer, CurrentOwnerUserId, cancellationToken);
        if (Input.MarketingConsent)
        {
            await _customerRepository.SetConsentAsync([id], true, Input.ConsentSource!, User.UserId(), CurrentOwnerUserId, cancellationToken);
        }

        StatusMessage = "Customer created.";

        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var allCustomers = await _customerRepository.GetAllAsync(CurrentOwnerUserId, cancellationToken);
        var sortedCustomers = SortCustomers(allCustomers);

        TotalItems = sortedCustomers.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        PageNumber = Math.Clamp(RequestedPage <= 0 ? 1 : RequestedPage, 1, TotalPages);

        Customers = sortedCustomers
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }

    public string NextSortDirection(string column)
    {
        var normalizedColumn = Normalize(column) ?? "name";
        var normalizedSort = Normalize(CustomerSort) ?? "name";
        var normalizedDirection = NormalizeSortDirection(CustomerSortDir);

        return string.Equals(normalizedSort, normalizedColumn, StringComparison.OrdinalIgnoreCase)
            && string.Equals(normalizedDirection, "asc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
    }

    public string SortIndicator(string column)
    {
        var normalizedColumn = Normalize(column) ?? "name";
        var normalizedSort = Normalize(CustomerSort) ?? "name";

        if (!string.Equals(normalizedSort, normalizedColumn, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return string.Equals(NormalizeSortDirection(CustomerSortDir), "asc", StringComparison.OrdinalIgnoreCase)
            ? " \u25B2"
            : " \u25BC";
    }

    private IReadOnlyList<Customer> SortCustomers(IReadOnlyList<Customer> customers)
    {
        var sortBy = (Normalize(CustomerSort) ?? "name").ToLowerInvariant();
        var sortDir = NormalizeSortDirection(CustomerSortDir);
        var ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);

        IOrderedEnumerable<Customer> sorted = sortBy switch
        {
            "whatsapp" => ascending
                ? customers.OrderBy(x => x.WhatsAppNumber, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : customers.OrderByDescending(x => x.WhatsAppNumber, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "email" => ascending
                ? customers.OrderBy(x => x.Email, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : customers.OrderByDescending(x => x.Email, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "service" => ascending
                ? customers.OrderBy(x => x.ServiceType, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : customers.OrderByDescending(x => x.ServiceType, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "interests" => ascending
                ? customers.OrderBy(x => x.Interests, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : customers.OrderByDescending(x => x.Interests, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            _ => ascending
                ? customers.OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : customers.OrderByDescending(x => x.FullName, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id)
        };

        return sorted.ToList();
    }

    private static string NormalizeSortDirection(string? value)
    {
        return string.Equals(value, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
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

    public sealed class CustomerInput
    {
        [Required]
        [StringLength(150)]
        [Display(Name = "Customer Name")]
        public string FullName { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "Phone")]
        public string? PhoneNumber { get; set; }

        [StringLength(20)]
        [Display(Name = "WhatsApp")]
        public string? WhatsAppNumber { get; set; }

        [EmailAddress]
        [StringLength(150)]
        public string? Email { get; set; }

        [StringLength(80)]
        [Display(Name = "Service Type")]
        public string? ServiceType { get; set; }

        [StringLength(300)]
        [Display(Name = "Interests")]
        public string? Interests { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Date of Birth")]
        public DateTime? DateOfBirth { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Anniversary")]
        public DateTime? AnniversaryDate { get; set; }

        [Display(Name = "Do not send WhatsApp")]
        public bool WhatsAppOptOut { get; set; }

        [Display(Name = "Agreed to receive offers and greetings")]
        public bool MarketingConsent { get; set; }

        [Display(Name = "How they agreed")]
        public string? ConsentSource { get; set; }
    }
}
