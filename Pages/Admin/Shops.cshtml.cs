using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using ServiceMitra.Messaging;
using ServiceMitra.Models.Admin;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Admin;

[Authorize(Policy = "AdminOrSuperAdmin")]
public sealed class ShopsModel : PageModel
{
    private readonly IAdminPanelRepository _adminPanelRepository;

    public ShopsModel(IAdminPanelRepository adminPanelRepository)
    {
        _adminPanelRepository = adminPanelRepository;
    }

    public IReadOnlyList<ShopItem> Shops { get; private set; } = [];
    public IReadOnlyList<AdminPerformanceItem> Performances { get; private set; } = [];
    public List<SelectListItem> AdminOptions { get; private set; } = [];
    public List<SelectListItem> ShopOwnerOptions { get; private set; } = [];

    [BindProperty]
    public CreateShopInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public bool IsSuperAdmin => User.IsInRole(AppRoles.SuperAdmin);

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        // An Admin creates shops only for themselves, and not for another Admin's shop owner.
        if (!IsSuperAdmin)
        {
            Input.AdminUserId = User.UserId() ?? 0;

            var shops = await _adminPanelRepository.GetShopsAsync(cancellationToken);
            if (Input.ShopOwnerUserId > 0 && !User.CanEditShopOwner(Input.ShopOwnerUserId, shops))
            {
                ModelState.AddModelError("Input.ShopOwnerUserId", "This shop owner is managed by another Admin.");
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        await _adminPanelRepository.CreateShopAsync(
            Input.ShopName.Trim(),
            Input.AdminUserId,
            Input.ShopOwnerUserId <= 0 ? null : Input.ShopOwnerUserId,
            cancellationToken);

        StatusMessage = "Shop created and linked to admin.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAssignAdminAsync(long shopId, long adminUserId, CancellationToken cancellationToken)
    {
        if (!IsSuperAdmin)
        {
            return Forbid();
        }

        if (shopId <= 0 || adminUserId <= 0)
        {
            StatusMessage = "Invalid shop or admin selection.";
            return RedirectToPage();
        }

        await _adminPanelRepository.AssignShopAdminAsync(shopId, adminUserId, cancellationToken);
        StatusMessage = "Shop reassigned to selected admin.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var admins = await _adminPanelRepository.GetAdminUsersAsync(cancellationToken);
        var owners = await _adminPanelRepository.GetShopOwnerUsersAsync(cancellationToken);

        AdminOptions = admins.Select(x => new SelectListItem(x.DisplayName, x.Id.ToString())).ToList();
        ShopOwnerOptions = new List<SelectListItem> { new("(None)", "0") };
        ShopOwnerOptions.AddRange(owners.Select(x => new SelectListItem(x.DisplayName, x.Id.ToString())));

        Shops = await _adminPanelRepository.GetShopsAsync(cancellationToken);

        if (!IsSuperAdmin)
        {
            var me = User.UserId()?.ToString();
            AdminOptions = AdminOptions.Where(x => x.Value == me).ToList();
            ShopOwnerOptions = ShopOwnerOptions
                .Where(x => x.Value == "0" || User.CanEditShopOwner(long.Parse(x.Value), Shops))
                .ToList();
        }

        Performances = await _adminPanelRepository.GetAdminPerformanceAsync(cancellationToken);
    }

    public sealed class CreateShopInput
    {
        [Required]
        [StringLength(150)]
        [Display(Name = "Shop Name")]
        public string ShopName { get; set; } = string.Empty;

        [Range(1, long.MaxValue)]
        [Display(Name = "Assigned Admin (Sales Rep)")]
        public long AdminUserId { get; set; }

        [Display(Name = "Shop Owner User (Optional)")]
        public long ShopOwnerUserId { get; set; }
    }
}
