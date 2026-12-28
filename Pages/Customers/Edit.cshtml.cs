using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Customers;

public sealed class EditModel : PageModel
{
    private readonly ICustomerRepository _customerRepository;

    public EditModel(ICustomerRepository customerRepository)
    {
        _customerRepository = customerRepository;
    }

    [BindProperty]
    public EditInput Input { get; set; } = new();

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
            WhatsAppOptOut = customer.WhatsAppOptOut
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (Input.Id <= 0)
        {
            Input.Id = id;
        }

        if (!ModelState.IsValid)
        {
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
    }
}
