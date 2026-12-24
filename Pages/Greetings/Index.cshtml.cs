using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Greetings;

public sealed class IndexModel : PageModel
{
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerMessageService _messageService;

    public IndexModel(ICustomerRepository customerRepository, ICustomerMessageService messageService)
    {
        _customerRepository = customerRepository;
        _messageService = messageService;
    }

    public List<SelectListItem> CustomerOptions { get; private set; } = [];

    [BindProperty]
    public GreetingInput Input { get; set; } = new()
    {
        Channel = "whatsapp",
        Subject = "Greetings from Service Provider"
    };

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadCustomersAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Input.Channel = string.IsNullOrWhiteSpace(Input.Channel)
            ? "whatsapp"
            : Input.Channel.Trim().ToLowerInvariant();

        if (Input.Channel is not ("whatsapp" or "email" or "sms"))
        {
            ModelState.AddModelError("Input.Channel", "Channel must be WhatsApp, Email or SMS.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCustomersAsync(cancellationToken);
            return Page();
        }

        var customer = await _customerRepository.GetByIdAsync(Input.CustomerId, CurrentOwnerUserId, cancellationToken);
        if (customer is null)
        {
            ModelState.AddModelError("Input.CustomerId", "Customer not found.");
            await LoadCustomersAsync(cancellationToken);
            return Page();
        }

        var subject = string.IsNullOrWhiteSpace(Input.Subject)
            ? "Greetings from Service Provider"
            : Input.Subject.Trim();

        var result = await _messageService.SendAsync(customer, Input.Channel, subject, Input.Message.Trim(), cancellationToken);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Failed to send greeting.");
            await LoadCustomersAsync(cancellationToken);
            return Page();
        }

        StatusMessage = "Greeting sent successfully.";
        return RedirectToPage();
    }

    private async Task LoadCustomersAsync(CancellationToken cancellationToken)
    {
        var customers = await _customerRepository.GetAllAsync(CurrentOwnerUserId, cancellationToken);
        CustomerOptions = customers
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToList();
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

    public sealed class GreetingInput
    {
        [Display(Name = "Customer")]
        [Range(1, long.MaxValue)]
        public long CustomerId { get; set; }

        [Required]
        [Display(Name = "Channel")]
        public string Channel { get; set; } = "whatsapp";

        [StringLength(200)]
        [Display(Name = "Subject (Email)")]
        public string? Subject { get; set; }

        [Required]
        [StringLength(500)]
        [Display(Name = "Message")]
        public string Message { get; set; } = string.Empty;
    }
}
