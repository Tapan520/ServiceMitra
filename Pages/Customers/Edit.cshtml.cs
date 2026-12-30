using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Customers;

public sealed class EditModel : PageModel
{
    private readonly ICustomerRepository _customerRepository;

    private readonly TimeZoneInfo _timeZone;

    public EditModel(ICustomerRepository customerRepository, IOptions<MessagingOptions> options)
    {
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        _customerRepository = customerRepository;
    }

    [BindProperty]
    public EditInput Input { get; set; } = new();

    /// <summary>When and how consent was last given or withdrawn.</summary>
    public string? ConsentNote { get; private set; }

    private void SetConsentNote(Customer customer) => ConsentNote = customer.MarketingConsentUtc is { } at
        ? $"{(customer.MarketingConsent ? "Agreed" : "Withdrawn")} on {TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(at, DateTimeKind.Utc), _timeZone):dd MMM yyyy} ({customer.MarketingConsentSource})."
        : "No consent recorded yet.";

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var customer = await _customerRepository.GetByIdAsync(id, CurrentOwnerUserId, cancellationToken);
        if (customer is null)
        {
            return NotFound();
        }

        Input = new EditInput
        {
            Id = customer.Id,
            FullName = customer.FullName,
            PhoneNumber = customer.PhoneNumber,
            WhatsAppNumber = customer.WhatsAppNumber,
            Email = customer.Email,
            ServiceType = customer.ServiceType,
            Interests = customer.Interests,
            DateOfBirth = customer.DateOfBirth,
            AnniversaryDate = customer.AnniversaryDate,
            WhatsAppOptOut = customer.WhatsAppOptOut,
            MarketingConsent = customer.MarketingConsent,
            ConsentSource = customer.MarketingConsentSource
        };
        SetConsentNote(customer);

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (Input.Id <= 0)
        {
            Input.Id = id;
        }

        var existing = await _customerRepository.GetByIdAsync(Input.Id, CurrentOwnerUserId, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        var consentChanged = Input.MarketingConsent != existing.MarketingConsent;
        if (consentChanged && Input.MarketingConsent && !ConsentSources.All.Contains(Input.ConsentSource))
        {
            ModelState.AddModelError(string.Empty, "Choose how the customer agreed to receive offers.");
        }

        if (!ModelState.IsValid)
        {
            SetConsentNote(existing);
            return Page();
        }

        await _customerRepository.UpdateAsync(new Customer
        {
            Id = Input.Id,
            FullName = Input.FullName.Trim(),
            PhoneNumber = Normalize(Input.PhoneNumber),
            WhatsAppNumber = Normalize(Input.WhatsAppNumber),
            Email = Normalize(Input.Email),
            ServiceType = Normalize(Input.ServiceType),
            Interests = Normalize(Input.Interests),
            DateOfBirth = Input.DateOfBirth,
            AnniversaryDate = Input.AnniversaryDate,
            WhatsAppOptOut = Input.WhatsAppOptOut
        }, CurrentOwnerUserId, cancellationToken);

        if (consentChanged)
        {
            var source = Input.MarketingConsent ? Input.ConsentSource! : ConsentSources.Withdrawn;
            await _customerRepository.SetConsentAsync([Input.Id], Input.MarketingConsent, source, User.UserId(), CurrentOwnerUserId, cancellationToken);
        }

        return RedirectToPage("/Customers/Index");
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

    public sealed class EditInput
    {
        [Required]
        public long Id { get; set; }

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
