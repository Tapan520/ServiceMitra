using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models.Admin;
using ServiceMitra.Models.Auth;
using ServiceMitra.Repositories;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Admin;

[Authorize(Policy = "AdminOrSuperAdmin")]
public sealed class EditShopOwnerModel : PageModel
{
    private readonly IUserAuthRepository _users;
    private readonly IAdminPanelRepository _adminPanel;
    private readonly IPasswordHasher _passwordHasher;

    public EditShopOwnerModel(IUserAuthRepository users, IAdminPanelRepository adminPanel, IPasswordHasher passwordHasher)
    {
        _users = users;
        _adminPanel = adminPanel;
        _passwordHasher = passwordHasher;
    }

    [BindProperty]
    public OwnerInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var (owner, shops, error) = await LoadOwnerAsync(id, cancellationToken);
        if (owner is null)
        {
            return error!;
        }

        Input = new OwnerInput
        {
            FullName = owner.FullName,
            Email = owner.Email,
            Shops = shops.Select(x => new ShopNameInput { Id = x.Id, Name = x.ShopName }).ToList()
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var (owner, shops, error) = await LoadOwnerAsync(id, cancellationToken);
        if (owner is null)
        {
            return error!;
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Input.Email.Trim().ToLowerInvariant();
        var existing = await _users.GetByEmailAsync(email, cancellationToken);
        if (existing is not null && existing.Id != owner.Id)
        {
            ModelState.AddModelError("Input.Email", "Email is already registered.");
            return Page();
        }

        await _users.UpdateUserProfileAsync(owner.Id, Input.FullName.Trim(), email, cancellationToken);

        foreach (var shop in shops)
        {
            // Only shops that belong to this owner can be renamed, whatever the form posts.
            var name = Input.Shops.FirstOrDefault(x => x.Id == shop.Id)?.Name.Trim();
            if (!string.IsNullOrWhiteSpace(name) && name != shop.ShopName)
            {
                await _adminPanel.RenameShopAsync(shop.Id, name, cancellationToken);
            }
        }

        var passwordReset = !string.IsNullOrWhiteSpace(Input.NewPassword);
        if (passwordReset)
        {
            await _users.UpdatePasswordHashAsync(owner.Id, _passwordHasher.Hash(Input.NewPassword!), cancellationToken);
        }

        await _users.AddAccessLogAsync(new AppUserAccessLogWrite
        {
            UserId = owner.Id,
            Email = email,
            EventType = "OwnerUpdated",
            IsSuccess = true,
            Message = $"{(passwordReset ? "Details and password" : "Details")} updated by user {User.UserId()}.",
            IpAddress = HttpContext.ClientAddress(),
            UserAgent = Request.Headers.UserAgent.ToString()
        }, cancellationToken);

        TempData["StatusMessage"] = $"{email} updated.";
        return RedirectToPage("/Admin/Users");
    }

    private async Task<(AppUserListItem? Owner, List<ShopItem> Shops, IActionResult? Error)> LoadOwnerAsync(
        long id,
        CancellationToken cancellationToken)
    {
        var owner = await _users.GetUserByIdAsync(id, cancellationToken);
        if (owner is null || owner.RoleName != AppRoles.ShopOwner)
        {
            return (null, [], NotFound());
        }

        var shops = await _adminPanel.GetShopsAsync(cancellationToken);
        if (!User.CanEditShopOwner(owner.Id, shops))
        {
            return (null, [], Forbid());
        }

        return (owner, shops.Where(x => x.ShopOwnerUserId == owner.Id).ToList(), null);
    }

    public sealed class OwnerInput
    {
        [Required]
        [StringLength(150)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [MinLength(8)]
        [DataType(DataType.Password)]
        [Display(Name = "New Password (optional)")]
        public string? NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        [Display(Name = "Confirm New Password")]
        public string? ConfirmPassword { get; set; }

        public List<ShopNameInput> Shops { get; set; } = [];
    }

    public sealed class ShopNameInput
    {
        public long Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;
    }
}
