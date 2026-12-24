using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using ServiceMitra.Models.Admin;
using ServiceMitra.Repositories;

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

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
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
