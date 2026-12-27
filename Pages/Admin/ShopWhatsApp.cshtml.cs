using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;

namespace ServiceMitra.Pages.Admin;

public sealed class ShopWhatsAppModel : PageModel
{
    private readonly IShopWhatsAppRepository _accounts;
    private readonly IMetaWhatsAppClient _meta;
    private readonly IMessagingRepository _messaging;
    private readonly IAdminPanelRepository _settings;

    public ShopWhatsAppModel(IShopWhatsAppRepository accounts, IMetaWhatsAppClient meta, IMessagingRepository messaging, IAdminPanelRepository settings)
    {
        _accounts = accounts;
        _meta = meta;
        _messaging = messaging;
        _settings = settings;
    }

    public IReadOnlyList<(ShopRef Shop, ShopWhatsAppAccount? Account)> Rows { get; private set; } = [];
    public ShopWhatsAppAccount? Current { get; private set; }
    public bool TestMode { get; private set; }
    public string WebhookUrl => $"{Request.Scheme}://{Request.Host}/api/webhooks/whatsapp";

    [BindProperty(SupportsGet = true)]
    public long Shop { get; set; }

    [BindProperty]
    public AccountInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken))
        {
            return Forbid();
        }

        if (Current is not null)
        {
            Input = new AccountInput
            {
                PhoneNumberId = Current.PhoneNumberId,
                BusinessAccountId = Current.BusinessAccountId,
                IsActive = Current.IsActive
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken) || Shop == 0)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var account = new ShopWhatsAppAccount
        {
            OwnerUserId = Shop,
            PhoneNumberId = Input.PhoneNumberId.Trim(),
            BusinessAccountId = Input.BusinessAccountId.Trim(),
            // Blank secret fields keep the saved values.
            AccessToken = string.IsNullOrWhiteSpace(Input.AccessToken) ? Current?.AccessToken ?? string.Empty : Input.AccessToken.Trim(),
            AppSecret = Input.RemoveAppSecret ? null
                : string.IsNullOrWhiteSpace(Input.AppSecret) ? Current?.AppSecret : Input.AppSecret.Trim(),
            IsActive = Input.IsActive
        };

        if (account.AccessToken.Length < 20 || account.AccessToken.Any(char.IsWhiteSpace))
        {
            ModelState.AddModelError("Input.AccessToken", "Paste the full access token, without spaces.");
            return Page();
        }

        var error = await CheckAsync(account, cancellationToken);
        if (error is not null)
        {
            ModelState.AddModelError(string.Empty, error);
            return Page();
        }

        await _accounts.SaveAsync(account, User.UserId(), cancellationToken);

        // Templates belong to a business account, so a new account means checking them again.
        if (Current is not null && Current.BusinessAccountId != account.BusinessAccountId)
        {
            foreach (var t in await _messaging.GetTemplatesAsync(Shop, cancellationToken))
            {
                await _messaging.SetTemplateStatusAsync(t.Id, TemplateStatuses.Draft, cancellationToken);
            }
        }

        StatusMessage = $"Verified with Meta and saved: {account.VerifiedName} {account.DisplayNumber}";
        return RedirectToPage(new { shop = Shop });
    }

    /// <summary>Repeats the Meta check with the saved details.</summary>
    public async Task<IActionResult> OnPostCheckAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken) || Current is null)
        {
            return Forbid();
        }

        var error = await CheckAsync(Current, cancellationToken);
        if (error is null)
        {
            await _accounts.SaveAsync(Current, User.UserId(), cancellationToken);
        }

        StatusMessage = error is null ? "Check passed." : $"Check failed: {error}";
        return RedirectToPage(new { shop = Shop });
    }

    private async Task<string?> CheckAsync(ShopWhatsAppAccount account, CancellationToken cancellationToken)
    {
        var platform = await _settings.GetIntegrationSettingsAsync(cancellationToken);
        if (account.PhoneNumberId == platform.WhatsAppPhoneNumberId)
        {
            return "This is the platform's own phone number ID. Each shop needs its own.";
        }

        if (await _accounts.IsUsedByAnotherShopAsync(account.OwnerUserId, account.PhoneNumberId, account.BusinessAccountId, cancellationToken))
        {
            return "This phone number ID or business account ID is already used by another shop.";
        }

        try
        {
            var number = await _meta.CheckAccountAsync(account.PhoneNumberId, account.BusinessAccountId, account.AccessToken, cancellationToken);
            account.DisplayNumber = number.DisplayNumber;
            account.VerifiedName = number.VerifiedName;
            account.QualityRating = number.QualityRating;
            account.LastCheckedUtc = DateTime.UtcNow;
            return null;
        }
        catch (MetaApiException ex)
        {
            return ex.Message;
        }
    }

    private async Task<bool> LoadAsync(CancellationToken cancellationToken)
    {
        var rows = new List<(ShopRef, ShopWhatsAppAccount?)>();
        foreach (var shop in await _accounts.GetShopsAsync(User.AdminScope(), cancellationToken))
        {
            rows.Add((shop, await _accounts.GetAsync(shop.OwnerUserId, cancellationToken)));
        }

        Rows = rows;
        TestMode = (await _settings.GetIntegrationSettingsAsync(cancellationToken)).WhatsAppUseConsoleStub;
        if (Shop == 0)
        {
            return true;
        }

        if (rows.All(x => x.Item1.OwnerUserId != Shop))
        {
            return false;
        }

        Current = rows.First(x => x.Item1.OwnerUserId == Shop).Item2;
        return true;
    }

    public sealed class AccountInput
    {
        [Required, RegularExpression(@"^\s*\d{5,25}\s*$", ErrorMessage = "Phone number ID is digits only (not the phone number).")]
        [Display(Name = "Phone number ID")]
        public string PhoneNumberId { get; set; } = string.Empty;

        [Required, RegularExpression(@"^\s*\d{5,25}\s*$", ErrorMessage = "Business account ID is digits only.")]
        [Display(Name = "WhatsApp Business Account ID")]
        public string BusinessAccountId { get; set; } = string.Empty;

        [StringLength(1000), Display(Name = "Permanent access token")]
        public string? AccessToken { get; set; }

        [StringLength(100), Display(Name = "App secret (only if the shop has its own Meta app)")]
        public string? AppSecret { get; set; }

        [Display(Name = "Remove the saved app secret")]
        public bool RemoveAppSecret { get; set; }

        [Display(Name = "Enabled")]
        public bool IsActive { get; set; } = true;
    }
}
