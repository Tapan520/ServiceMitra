using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Messaging;

public sealed class IndexModel : PageModel
{
    private readonly IMessagingRepository _repository;

    private readonly IShopWhatsAppRepository _accounts;

    public IndexModel(IMessagingRepository repository, IShopWhatsAppRepository accounts)
    {
        _accounts = accounts;
        _repository = repository;
    }

    public IReadOnlyList<MessageTemplate> Templates { get; private set; } = [];
    public IReadOnlyList<ShopOccasionSetting> Settings { get; private set; } = [];
    public IReadOnlyList<SpecialOccasion> Occasions { get; private set; } = [];
    public ShopWhatsAppAccount? Account { get; private set; }
    public bool IsPlatformDefault => !User.IsInRole(AppRoles.ShopOwner);

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Templates = await _repository.GetTemplatesAsync(OwnerId, cancellationToken);
        Account = IsPlatformDefault ? null : await _accounts.GetAsync(OwnerId, cancellationToken);
        Settings = await _repository.GetSettingsAsync(OwnerId, cancellationToken);
        Occasions = await _repository.GetSpecialOccasionsAsync(OwnerId, cancellationToken);
    }

    public async Task<IActionResult> OnPostSettingAsync(
        string occasionType, long templateId, bool sendWhatsApp, bool sendSms, bool sendEmail,
        TimeSpan? sendTime, string? offerText, bool isEnabled, CancellationToken cancellationToken)
    {
        if (occasionType is not (OccasionTypes.Service or OccasionTypes.Bill or OccasionTypes.Birthday or OccasionTypes.Anniversary))
        {
            return BadRequest();
        }

        // Service reminders and bills have no schedule of their own.
        var isService = occasionType is OccasionTypes.Service or OccasionTypes.Bill;

        // Choosing no template removes the setting.
        if (templateId == 0)
        {
            await _repository.DeleteSettingAsync(OwnerId, occasionType, cancellationToken);
            StatusMessage = $"Removed the {occasionType} template.";
            return RedirectToPage();
        }

        var channels = isService || sendWhatsApp || sendSms || sendEmail;
        var error = await CheckTemplateAsync(templateId, occasionType, offerText, cancellationToken)
            ?? (channels ? null : "Select at least one channel.");
        if (error is not null)
        {
            ErrorMessage = error;
            return RedirectToPage();
        }

        await _repository.SaveSettingAsync(new ShopOccasionSetting
        {
            OwnerUserId = OwnerId,
            OccasionType = occasionType,
            TemplateId = templateId,
            SendWhatsApp = sendWhatsApp,
            SendSms = sendSms,
            SendEmail = sendEmail,
            SendTime = ValidTime(sendTime),
            OfferText = Clean(offerText),
            IsEnabled = isService || isEnabled
        }, cancellationToken);

        StatusMessage = $"Saved {occasionType} settings.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddOccasionAsync(
        string? title, DateTime? occasionDate, bool repeatsYearly, long templateId,
        bool sendWhatsApp, bool sendSms, bool sendEmail, TimeSpan? sendTime, string? offerText,
        CancellationToken cancellationToken)
    {
        var error = string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120 ? "Enter a title of up to 120 characters."
            : occasionDate is null ? "Choose a date."
            : !(sendWhatsApp || sendSms || sendEmail) ? "Select at least one channel."
            : await CheckTemplateAsync(templateId, OccasionTypes.Festival, offerText, cancellationToken);

        if (error is not null)
        {
            ErrorMessage = error;
            return RedirectToPage();
        }

        await _repository.AddSpecialOccasionAsync(new SpecialOccasion
        {
            OwnerUserId = OwnerId,
            Title = title!.Trim(),
            OccasionDate = occasionDate!.Value,
            RepeatsYearly = repeatsYearly,
            TemplateId = templateId,
            SendWhatsApp = sendWhatsApp,
            SendSms = sendSms,
            SendEmail = sendEmail,
            SendTime = ValidTime(sendTime),
            OfferText = Clean(offerText)
        }, cancellationToken);

        StatusMessage = "Special occasion added.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteOccasionAsync(long id, CancellationToken cancellationToken)
    {
        await _repository.DeleteSpecialOccasionAsync(id, OwnerId, cancellationToken);
        StatusMessage = "Special occasion removed.";
        return RedirectToPage();
    }

    private async Task<string?> CheckTemplateAsync(long templateId, string occasionType, string? offerText, CancellationToken cancellationToken)
    {
        var template = await _repository.GetTemplateAsync(templateId, cancellationToken);
        if (template is null || template.OwnerUserId != OwnerId || template.Status != TemplateStatuses.Approved || template.OccasionType != occasionType)
        {
            return "Select an approved template for this occasion.";
        }

        if (offerText?.Trim().Length > 200)
        {
            return "Offer text can be up to 200 characters.";
        }

        return template.VariableList.Contains("offer") && string.IsNullOrWhiteSpace(offerText)
            ? "This template needs offer text."
            : null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static TimeSpan ValidTime(TimeSpan? value) =>
        value is { } t && t >= TimeSpan.Zero && t < TimeSpan.FromDays(1) ? t : new TimeSpan(10, 0, 0);

    // Admins edit the platform defaults (owner 0).
    private long OwnerId =>
        IsPlatformDefault ? 0 : long.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
}
