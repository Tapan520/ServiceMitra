using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using ServiceMitra.Notifications;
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
    public string? AocWebhookUrl => Current is { IsAoc: true, WebhookKey: { } key } ? $"{Request.Scheme}://{Request.Host}/api/webhooks/aoc/{key}" : null;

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
            Input = Current.IsAoc
                ? new AccountInput { Provider = Current.Provider, FromNumber = Current.PhoneNumberId, IsActive = Current.IsActive }
                : new AccountInput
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

        // Each provider has its own fields; the other provider's are not checked.
        if (Input.Provider == WhatsAppProviders.Aoc)
        {
            return await SaveAocAsync(cancellationToken);
        }

        ModelState.Remove("Input.FromNumber");
        ModelState.Remove("Input.ApiKey");
        if (string.IsNullOrWhiteSpace(Input.PhoneNumberId))
        {
            ModelState.AddModelError("Input.PhoneNumberId", "Enter the phone number ID.");
        }

        if (string.IsNullOrWhiteSpace(Input.BusinessAccountId))
        {
            ModelState.AddModelError("Input.BusinessAccountId", "Enter the business account ID.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var account = new ShopWhatsAppAccount
        {
            OwnerUserId = Shop,
            PhoneNumberId = Input.PhoneNumberId!.Trim(),
            BusinessAccountId = Input.BusinessAccountId!.Trim(),
            // Blank secret fields keep the saved values.
            AccessToken = string.IsNullOrWhiteSpace(Input.AccessToken) ? (Current is { IsAoc: false } ? Current.AccessToken : string.Empty) : Input.AccessToken.Trim(),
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

        await SaveAccountAsync(account, cancellationToken);
        StatusMessage = $"Verified with Meta and saved: {account.VerifiedName} {account.DisplayNumber}";
        return RedirectToPage(new { shop = Shop });
    }

    private async Task<IActionResult> SaveAocAsync(CancellationToken cancellationToken)
    {
        ModelState.Remove("Input.PhoneNumberId");
        ModelState.Remove("Input.BusinessAccountId");

        var from = AocPortal.Number(Input.FromNumber ?? string.Empty);
        var apiKey = string.IsNullOrWhiteSpace(Input.ApiKey) ? (Current is { IsAoc: true } ? Current.AccessToken : string.Empty) : Input.ApiKey.Trim();
        if (from.Length is < 11 or > 15)
        {
            ModelState.AddModelError("Input.FromNumber", "Enter the WhatsApp number with its country code, such as 919785065692.");
        }

        if (apiKey.Length < 10 || apiKey.Any(char.IsWhiteSpace))
        {
            ModelState.AddModelError("Input.ApiKey", "Paste the full API key, without spaces.");
        }

        // AOC accounts have no business account ID, but the column must be unique.
        var account = new ShopWhatsAppAccount
        {
            OwnerUserId = Shop,
            Provider = WhatsAppProviders.Aoc,
            PhoneNumberId = from,
            BusinessAccountId = $"aoc:{Shop}",
            AccessToken = apiKey,
            DisplayNumber = "+" + from,
            VerifiedName = "AOC Portal",
            WebhookKey = Current?.WebhookKey ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
            IsActive = Input.IsActive,
            LastCheckedUtc = DateTime.UtcNow
        };

        if (ModelState.IsValid && await _accounts.IsUsedByAnotherShopAsync(Shop, account.PhoneNumberId, account.BusinessAccountId, cancellationToken))
        {
            ModelState.AddModelError("Input.FromNumber", "This number is already used by another shop.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await SaveAccountAsync(account, cancellationToken);
        StatusMessage = "Saved. AOC details cannot be checked in advance, so send a test bill to confirm them.";
        return RedirectToPage(new { shop = Shop });
    }

    private async Task SaveAccountAsync(ShopWhatsAppAccount account, CancellationToken cancellationToken)
    {
        await _accounts.SaveAsync(account, User.UserId(), cancellationToken);

        // Templates belong to a business account, so a new account means checking them again.
        if (Current is not null && Current.BusinessAccountId != account.BusinessAccountId)
        {
            foreach (var t in await _messaging.GetTemplatesAsync(Shop, cancellationToken))
            {
                await _messaging.SetTemplateStatusAsync(t.Id, TemplateStatuses.Draft, cancellationToken);
            }
        }
    }

    /// <summary>Repeats the Meta check with the saved details.</summary>
    public async Task<IActionResult> OnPostCheckAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken) || Current is null || Current.IsAoc)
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
        public string Provider { get; set; } = WhatsAppProviders.Meta;

        [StringLength(20), Display(Name = "WhatsApp From number (with country code)")]
        public string? FromNumber { get; set; }

        [StringLength(200), Display(Name = "AOC API key")]
        public string? ApiKey { get; set; }

        [RegularExpression(@"^\s*\d{5,25}\s*$", ErrorMessage = "Phone number ID is digits only (not the phone number).")]
        [Display(Name = "Phone number ID")]
        public string? PhoneNumberId { get; set; }

        [RegularExpression(@"^\s*\d{5,25}\s*$", ErrorMessage = "Business account ID is digits only.")]
        [Display(Name = "WhatsApp Business Account ID")]
        public string? BusinessAccountId { get; set; }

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
