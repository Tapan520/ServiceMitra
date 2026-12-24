using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Admin;
using ServiceMitra.Repositories;

namespace ServiceMitra.Pages.Admin;

[Authorize(Policy = "AdminOrSuperAdmin")]
public sealed class SettingsModel : PageModel
{
    private readonly IAdminPanelRepository _adminPanelRepository;

    public SettingsModel(IAdminPanelRepository adminPanelRepository)
    {
        _adminPanelRepository = adminPanelRepository;
    }

    [BindProperty]
    public SettingsInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var settings = await _adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);
        Input = new SettingsInput
        {
            ExternalApiBaseUrl = settings.ExternalApiBaseUrl,
            ExternalApiToken = settings.ExternalApiToken,
            WhatsAppUseConsoleStub = settings.WhatsAppUseConsoleStub,
            WhatsAppBaseUrl = settings.WhatsAppBaseUrl,
            WhatsAppApiVersion = settings.WhatsAppApiVersion,
            WhatsAppPhoneNumberId = settings.WhatsAppPhoneNumberId,
            WhatsAppAccessToken = settings.WhatsAppAccessToken,
            WhatsAppWebhookVerifyToken = settings.WhatsAppWebhookVerifyToken,
            WhatsAppAppSecret = settings.WhatsAppAppSecret,
            EmailFromName = settings.EmailFromName,
            EmailFromEmail = settings.EmailFromEmail,
            EmailSmtpHost = settings.EmailSmtpHost,
            EmailSmtpPort = settings.EmailSmtpPort,
            EmailSmtpUser = settings.EmailSmtpUser,
            EmailSmtpPassword = settings.EmailSmtpPassword,
            EmailUseSsl = settings.EmailUseSsl ?? true,
            SmsUseConsoleStub = settings.SmsUseConsoleStub,
            SmsProviderName = settings.SmsProviderName,
            SmsBaseUrl = settings.SmsBaseUrl,
            SmsAccountSid = settings.SmsAccountSid,
            SmsAuthToken = settings.SmsAuthToken,
            SmsFromNumber = settings.SmsFromNumber
        };
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        await _adminPanelRepository.SaveIntegrationSettingsAsync(new IntegrationSettings
        {
            ExternalApiBaseUrl = Normalize(Input.ExternalApiBaseUrl),
            ExternalApiToken = Normalize(Input.ExternalApiToken),
            WhatsAppUseConsoleStub = Input.WhatsAppUseConsoleStub,
            WhatsAppBaseUrl = Normalize(Input.WhatsAppBaseUrl),
            WhatsAppApiVersion = Normalize(Input.WhatsAppApiVersion),
            WhatsAppPhoneNumberId = Normalize(Input.WhatsAppPhoneNumberId),
            WhatsAppAccessToken = Normalize(Input.WhatsAppAccessToken),
            WhatsAppWebhookVerifyToken = Normalize(Input.WhatsAppWebhookVerifyToken),
            WhatsAppAppSecret = Normalize(Input.WhatsAppAppSecret),
            EmailFromName = Normalize(Input.EmailFromName),
            EmailFromEmail = Normalize(Input.EmailFromEmail),
            EmailSmtpHost = Normalize(Input.EmailSmtpHost),
            EmailSmtpPort = Input.EmailSmtpPort,
            EmailSmtpUser = Normalize(Input.EmailSmtpUser),
            EmailSmtpPassword = Normalize(Input.EmailSmtpPassword),
            EmailUseSsl = Input.EmailUseSsl,
            SmsUseConsoleStub = Input.SmsUseConsoleStub,
            SmsProviderName = Normalize(Input.SmsProviderName),
            SmsBaseUrl = Normalize(Input.SmsBaseUrl),
            SmsAccountSid = Normalize(Input.SmsAccountSid),
            SmsAuthToken = Normalize(Input.SmsAuthToken),
            SmsFromNumber = Normalize(Input.SmsFromNumber)
        }, cancellationToken);

        StatusMessage = "Integration settings updated.";
        return RedirectToPage();
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public sealed class SettingsInput
    {
        [Display(Name = "External API Base URL")]
        [StringLength(300)]
        public string? ExternalApiBaseUrl { get; set; }

        [Display(Name = "External API Token")]
        [StringLength(500)]
        public string? ExternalApiToken { get; set; }

        [Display(Name = "WhatsApp: Use Console Stub")]
        public bool WhatsAppUseConsoleStub { get; set; } = true;

        [Display(Name = "WhatsApp Base URL")]
        [StringLength(300)]
        public string? WhatsAppBaseUrl { get; set; }

        [Display(Name = "WhatsApp API Version")]
        [StringLength(20)]
        public string? WhatsAppApiVersion { get; set; }

        [Display(Name = "WhatsApp Phone Number ID")]
        [StringLength(80)]
        public string? WhatsAppPhoneNumberId { get; set; }

        [Display(Name = "WhatsApp Access Token")]
        [StringLength(500)]
        public string? WhatsAppAccessToken { get; set; }

        [Display(Name = "WhatsApp Webhook Verify Token")]
        [StringLength(200)]
        public string? WhatsAppWebhookVerifyToken { get; set; }

        [Display(Name = "WhatsApp App Secret")]
        [StringLength(300)]
        public string? WhatsAppAppSecret { get; set; }

        [Display(Name = "Email From Name")]
        [StringLength(150)]
        public string? EmailFromName { get; set; }

        [Display(Name = "Email From Address")]
        [EmailAddress]
        [StringLength(150)]
        public string? EmailFromEmail { get; set; }

        [Display(Name = "SMTP Host")]
        [StringLength(150)]
        public string? EmailSmtpHost { get; set; }

        [Display(Name = "SMTP Port")]
        [Range(1, 65535)]
        public int? EmailSmtpPort { get; set; }

        [Display(Name = "SMTP Username")]
        [StringLength(150)]
        public string? EmailSmtpUser { get; set; }

        [Display(Name = "SMTP Password")]
        [StringLength(300)]
        public string? EmailSmtpPassword { get; set; }

        [Display(Name = "Use SSL")]
        public bool EmailUseSsl { get; set; } = true;

        [Display(Name = "SMS: Use Console Stub")]
        public bool SmsUseConsoleStub { get; set; } = true;

        [Display(Name = "SMS Provider Name")]
        [StringLength(100)]
        public string? SmsProviderName { get; set; }

        [Display(Name = "SMS Base URL")]
        [StringLength(300)]
        public string? SmsBaseUrl { get; set; }

        [Display(Name = "SMS Account SID")]
        [StringLength(100)]
        public string? SmsAccountSid { get; set; }

        [Display(Name = "SMS Auth Token")]
        [StringLength(200)]
        public string? SmsAuthToken { get; set; }

        [Display(Name = "SMS From Number")]
        [StringLength(30)]
        public string? SmsFromNumber { get; set; }
    }
}
