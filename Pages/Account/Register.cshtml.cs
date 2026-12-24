using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Auth;
using ServiceMitra.Repositories;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Account;

[AllowAnonymous]
public sealed class RegisterModel : PageModel
{
    private readonly IUserAuthRepository _userAuthRepository;
    private readonly IPasswordHasher _passwordHasher;

    public RegisterModel(IUserAuthRepository userAuthRepository, IPasswordHasher passwordHasher)
    {
        _userAuthRepository = userAuthRepository;
        _passwordHasher = passwordHasher;
    }

    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    public IReadOnlyList<string> AllowedRequestedRoles => [AppRoles.ShopOwner];

    [TempData]
    public string? StatusMessage { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var selectedRole = string.IsNullOrWhiteSpace(Input.RoleName)
            ? AppRoles.ShopOwner
            : Input.RoleName.Trim();

        if (!AllowedRequestedRoles.Contains(selectedRole, StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Input.RoleName", "Invalid role selection.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var normalizedEmail = Input.Email.Trim().ToLowerInvariant();
        var existing = await _userAuthRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existing is not null)
        {
            ModelState.AddModelError("Input.Email", "Email is already registered.");
            return Page();
        }

        await _userAuthRepository.CreateUserAsync(new CreateAppUserRequest
        {
            FullName = Input.FullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.Hash(Input.Password),
            RoleName = selectedRole,
            IsActive = true,
            ApprovalStatus = UserApprovalStatuses.Pending,
            ApprovedByUserId = null,
            ApprovedUtc = null
        }, cancellationToken);

        StatusMessage = "Registration submitted. Please wait for admin approval before login.";
        return RedirectToPage("/Account/Login");
    }

    public sealed class RegisterInput
    {
        [Required]
        [StringLength(150)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Requested Role")]
        public string RoleName { get; set; } = AppRoles.ShopOwner;
    }
}
