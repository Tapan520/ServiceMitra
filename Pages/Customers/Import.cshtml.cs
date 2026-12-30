using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Customers;

public sealed class ImportModel : PageModel
{
    private const long MaxFileBytes = 1024 * 1024;

    private readonly ICustomerRepository _customers;
    private readonly IAdminPanelRepository _adminPanel;

    public ImportModel(ICustomerRepository customers, IAdminPanelRepository adminPanel)
    {
        _customers = customers;
        _adminPanel = adminPanel;
    }

    /// <summary>Admins choose which shop owner the customers belong to.</summary>
    public bool ChoosesShop => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.SuperAdmin);

    public List<(long OwnerId, string Name)> ShopChoices { get; private set; } = [];
    public List<CustomerCsvRow> Rows { get; private set; } = [];
    public string? FileData { get; private set; }

    [BindProperty]
    public long OwnerId { get; set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) => await LoadShopsAsync(cancellationToken);

    public IActionResult OnGetTemplate() =>
        File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(CustomerCsv.Header + "\r\n")).ToArray(),
            "text/csv", "customers-template.csv");

    public async Task<IActionResult> OnPostPreviewAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        await LoadShopsAsync(cancellationToken);

        if (file is null || file.Length == 0 || file.Length > MaxFileBytes)
        {
            ModelState.AddModelError(string.Empty, "Choose a CSV file of up to 1 MB.");
            return Page();
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, cancellationToken);
        var data = Convert.ToBase64String(stream.ToArray());

        if (await ReadRowsAsync(data, cancellationToken))
        {
            FileData = data;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostImportAsync(string? fileData, CancellationToken cancellationToken)
    {
        await LoadShopsAsync(cancellationToken);

        if (!await ReadRowsAsync(fileData, cancellationToken))
        {
            return Page();
        }

        var owner = SelectedOwner();
        var added = 0;
        foreach (var row in Rows.Where(x => x.Problem is null))
        {
            var id = await _customers.CreateAsync(row.Customer, owner, cancellationToken);
            if (row.Customer.MarketingConsent)
            {
                await _customers.SetConsentAsync([id], true, ConsentSources.CsvImport, User.UserId(), owner, cancellationToken);
            }

            added++;
        }

        var skipped = Rows.Count - added;
        StatusMessage = $"{added} customer(s) imported. {skipped} row(s) skipped.";
        return RedirectToPage();
    }

    private async Task<bool> ReadRowsAsync(string? data, CancellationToken cancellationToken)
    {
        var owner = SelectedOwner();
        if (owner is null)
        {
            ModelState.AddModelError(string.Empty, "Choose the shop these customers belong to.");
            return false;
        }

        try
        {
            var text = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(data ?? string.Empty));
            Rows = CustomerCsv.MarkDuplicates(CustomerCsv.Read(text), await _customers.GetAllAsync(owner, cancellationToken));
            return true;
        }
        catch (DecoderFallbackException)
        {
            ModelState.AddModelError(string.Empty, "Save the file as \"CSV UTF-8\" and upload it again.");
        }
        catch (FormatException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }

        return false;
    }

    // The posted shop is accepted only if it is one this user may choose.
    private long? SelectedOwner()
    {
        if (!ChoosesShop)
        {
            return User.UserId();
        }

        return ShopChoices.Any(x => x.OwnerId == OwnerId) ? OwnerId : null;
    }

    private async Task LoadShopsAsync(CancellationToken cancellationToken)
    {
        if (!ChoosesShop)
        {
            return;
        }

        var shops = await _adminPanel.GetShopsAsync(cancellationToken);
        ShopChoices = shops
            .Where(x => x.ShopOwnerUserId.HasValue && User.CanEditShopOwner(x.ShopOwnerUserId.Value, shops))
            .GroupBy(x => x.ShopOwnerUserId!.Value)
            .Select(g => (g.Key, $"{g.First().ShopName} ({g.First().ShopOwnerName})"))
            .ToList();
    }
}
