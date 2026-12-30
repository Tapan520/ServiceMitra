using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Models.Admin;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Admin;

[Authorize(Policy = "AdminOrSuperAdmin")]
public sealed class ShopsModel : PageModel
{
    private readonly IAdminPanelRepository _adminPanelRepository;

    private readonly IMessageControlRepository _control;
    private readonly IMessageGate _gate;

    /// <summary>Messages used this month and the limit, by shop owner.</summary>
    public Dictionary<long, ShopUsage> Usage { get; } = [];

    public ShopsModel(IAdminPanelRepository adminPanelRepository, IMessageControlRepository control, IMessageGate gate)
    {
        _adminPanelRepository = adminPanelRepository;
        _control = control;
        _gate = gate;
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

    public async Task<IActionResult> OnPostLimitAsync(long ownerUserId, int? monthlyLimit, CancellationToken cancellationToken)
    {
        // Limits control cost, so only the Super Admin sets them.
        if (!IsSuperAdmin)
        {
            return Forbid();
        }

        var shops = await _adminPanelRepository.GetShopsAsync(cancellationToken);
        // ModelState.IsValid would also check the Create Shop form, which was not posted.
        if (ModelState[nameof(monthlyLimit)] is { Errors.Count: > 0 }
            || monthlyLimit is < 0 or > 10_000_000
            || shops.All(x => x.ShopOwnerUserId != ownerUserId))
        {
            StatusMessage = "Enter a limit from 0 to 10000000, or leave it blank for no limit.";
            return RedirectToPage();
        }

        await _control.SetMonthlyLimitAsync(ownerUserId, monthlyLimit, cancellationToken);
        StatusMessage = monthlyLimit is null ? "Limit removed." : $"Monthly limit set to {monthlyLimit}.";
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
        foreach (var owner in Shops.Where(x => x.ShopOwnerUserId.HasValue).Select(x => x.ShopOwnerUserId!.Value).Distinct())
        {
            Usage[owner] = await _control.GetUsageAsync(owner, _gate.CurrentPeriod, cancellationToken);
        }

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
