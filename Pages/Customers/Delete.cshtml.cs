using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Customers;

public sealed class DeleteModel : PageModel
{
    private readonly ICustomerRepository _customers;
    private readonly IAdminPanelRepository _adminPanel;

    public DeleteModel(ICustomerRepository customers, IAdminPanelRepository adminPanel)
    {
        _customers = customers;
        _adminPanel = adminPanel;
    }

    public Customer Customer { get; private set; } = new();
    public int Bills { get; private set; }
    public int Orders { get; private set; }
    public int Messages { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { } customer)
        {
            return NotFound();
        }

        Customer = customer;
        (Bills, Orders, Messages) = await _customers.CountRecordsAsync(id, cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { } customer
            || !await _customers.DeleteAsync(id, OwnerScope, cancellationToken))
        {
            return NotFound();
        }

        TempData["StatusMessage"] = $"{customer.FullName} and their records were deleted.";
        return RedirectToPage("/Customers/Index");
    }

    // Shops delete their own customers; an Admin only those of shops assigned to them.
    private async Task<Customer?> FindAsync(long id, CancellationToken cancellationToken)
    {
        var customer = await _customers.GetByIdAsync(id, OwnerScope, cancellationToken);
        if (customer?.OwnerUserId is { } owner && OwnerScope is null
            && !User.CanEditShopOwner(owner, await _adminPanel.GetShopsAsync(cancellationToken)))
        {
            return null;
        }

        return customer;
    }

    private long? OwnerScope => User.IsInRole(AppRoles.ShopOwner) || User.IsInRole(AppRoles.Customer) ? User.UserId() ?? 0 : null;
}
