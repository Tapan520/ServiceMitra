using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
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

    [BindProperty]
    public CustomerInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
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

        await _customerRepository.CreateAsync(customer, CurrentOwnerUserId, cancellationToken);
        StatusMessage = "Customer created.";

        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var allCustomers = await _customerRepository.GetAllAsync(CurrentOwnerUserId, cancellationToken);
        TotalItems = allCustomers.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        PageNumber = Math.Clamp(RequestedPage <= 0 ? 1 : RequestedPage, 1, TotalPages);

        Customers = allCustomers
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
    }
}
