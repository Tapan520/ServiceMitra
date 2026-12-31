using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;

namespace ServiceMitra.Pages.Admin;

public sealed class TemplatesModel : PageModel
{
    private readonly IMessagingRepository _repository;
    private readonly IShopWhatsAppRepository _accounts;
    private readonly IMetaWhatsAppClient _meta;

    public TemplatesModel(IMessagingRepository repository, IShopWhatsAppRepository accounts, IMetaWhatsAppClient meta)
    {
        _repository = repository;
        _accounts = accounts;
        _meta = meta;
    }

    public IReadOnlyList<MessageTemplate> Templates { get; private set; } = [];
    public IReadOnlyList<ShopRef> Shops { get; private set; } = [];
    public IReadOnlyList<MetaTemplate> MetaTemplates { get; private set; } = [];
    public ShopWhatsAppAccount? Account { get; private set; }
    public string? MetaError { get; private set; }

    /// <summary>A shop's templates are read from Meta, except with AOC Portal, where the admin copies them in.</summary>
    public bool ChecksMeta => Shop != 0 && Account?.IsAoc != true;

    [BindProperty(SupportsGet = true)]
    public long Shop { get; set; }

    [BindProperty]
    public TemplateInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(long? id, string? metaName, string? language, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken))
        {
            return Forbid();
        }

        var t = Templates.FirstOrDefault(x => x.Id == id);
        if (t is not null)
        {
            Input = new TemplateInput
            {
                Id = t.Id,
                DisplayName = t.DisplayName,
                OccasionType = t.OccasionType,
                MetaTemplateName = t.MetaTemplateName,
                LanguageCode = t.LanguageCode,
                Category = t.Category,
                BodyText = t.BodyText,
                Variables = t.Variables,
                EmailSubject = t.EmailSubject,
                Status = t.Status
            };
        }
        else if (MetaTemplates.FirstOrDefault(x => x.Name == metaName && x.Language == language) is { } meta)
        {
            Input = new TemplateInput
            {
                DisplayName = meta.Name.Replace('_', ' '),
                MetaTemplateName = meta.Name,
                LanguageCode = meta.Language,
                Category = meta.Category,
                BodyText = meta.Body
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken) || (Input.Id != 0 && Templates.All(x => x.Id != Input.Id)))
        {
            return Forbid();
        }

        // When checked with Meta, body, category and status come from Meta, not from the form.
        if (ChecksMeta)
        {
            ModelState.Remove("Input.BodyText");
            ModelState.Remove("Input.Category");
        }
        else if (string.IsNullOrWhiteSpace(Input.BodyText))
        {
            ModelState.AddModelError("Input.BodyText", "Enter the message body.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var template = new MessageTemplate
        {
            Id = Input.Id,
            OwnerUserId = Shop,
            DisplayName = Input.DisplayName.Trim(),
            OccasionType = Input.OccasionType,
            MetaTemplateName = Input.MetaTemplateName.Trim(),
            LanguageCode = Input.LanguageCode.Trim(),
            Category = Input.Category,
            BodyText = Input.BodyText?.Trim() ?? string.Empty,
            Variables = Input.Variables?.Replace(" ", string.Empty) ?? string.Empty,
            EmailSubject = string.IsNullOrWhiteSpace(Input.EmailSubject) ? null : Input.EmailSubject.Trim(),
            Status = Input.Status
        };

        var errors = new List<string>();
        if (ChecksMeta)
        {
            var meta = MetaTemplates.FirstOrDefault(x => x.Name == template.MetaTemplateName && x.Language == template.LanguageCode);
            var problem = MetaError ?? CheckMeta(meta);
            if (problem is not null)
            {
                errors.Add(problem);
            }
            else
            {
                template.BodyText = meta!.Body;
                template.Category = meta.Category;
                template.Status = Input.Status == TemplateStatuses.Disabled ? TemplateStatuses.Disabled : TemplateStatuses.Approved;
            }
        }

        if (errors.Count == 0)
        {
            errors.AddRange(TemplateRenderer.Validate(template));
            if (!OccasionTypes.All.Contains(template.OccasionType) || !TemplateStatuses.All.Contains(template.Status)
                || template.Category is not ("UTILITY" or "MARKETING"))
            {
                errors.Add("Invalid occasion, category or status.");
            }

            if (Templates.Any(x => x.Id != template.Id && x.OccasionType == template.OccasionType
                && x.MetaTemplateName == template.MetaTemplateName && x.LanguageCode == template.LanguageCode))
            {
                errors.Add("This template name and language already exist for this occasion.");
            }
        }

        if (errors.Count > 0)
        {
            errors.ForEach(e => ModelState.AddModelError(string.Empty, e));
            return Page();
        }

        await _repository.SaveTemplateAsync(template, User.UserId(), cancellationToken);
        StatusMessage = "Template saved.";
        return RedirectToPage(new { shop = Shop });
    }

    public async Task<IActionResult> OnPostStatusAsync(long id, string status, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken))
        {
            return Forbid();
        }

        var template = Templates.FirstOrDefault(x => x.Id == id);
        if (template is null || !TemplateStatuses.All.Contains(status))
        {
            return BadRequest();
        }

        if (ChecksMeta && status == TemplateStatuses.Approved)
        {
            var meta = MetaTemplates.FirstOrDefault(x => x.Name == template.MetaTemplateName && x.Language == template.LanguageCode);
            var problem = MetaError ?? CheckMeta(meta);
            if (problem is null)
            {
                template.BodyText = meta!.Body;
                template.Category = meta.Category;
                template.Status = TemplateStatuses.Approved;
                problem = TemplateRenderer.Validate(template).FirstOrDefault();
            }

            if (problem is not null)
            {
                StatusMessage = $"Not approved: {problem}";
                return RedirectToPage(new { shop = Shop });
            }

            await _repository.SaveTemplateAsync(template, User.UserId(), cancellationToken);
        }
        else
        {
            await _repository.SetTemplateStatusAsync(id, status, cancellationToken);
        }

        StatusMessage = $"Template marked {status}.";
        return RedirectToPage(new { shop = Shop });
    }

    /// <summary>Re-reads every template of the shop from Meta and updates its body and status.</summary>
    public async Task<IActionResult> OnPostSyncAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken) || !ChecksMeta)
        {
            return Forbid();
        }

        if (MetaError is not null)
        {
            StatusMessage = $"Could not check: {MetaError}";
            return RedirectToPage(new { shop = Shop });
        }

        var usable = 0;
        foreach (var template in Templates)
        {
            var meta = MetaTemplates.FirstOrDefault(x => x.Name == template.MetaTemplateName && x.Language == template.LanguageCode);
            var ok = CheckMeta(meta) is null;
            if (ok)
            {
                template.BodyText = meta!.Body;
                template.Category = meta.Category;
                ok = TemplateRenderer.Validate(template).Count == 0;
            }

            if (template.Status != TemplateStatuses.Disabled)
            {
                template.Status = ok ? TemplateStatuses.Approved : TemplateStatuses.Draft;
            }

            usable += template.Status == TemplateStatuses.Approved ? 1 : 0;
            await _repository.SaveTemplateAsync(template, User.UserId(), cancellationToken);
        }

        StatusMessage = $"Checked {Templates.Count} template(s) with Meta; {usable} approved.";
        return RedirectToPage(new { shop = Shop });
    }

    private async Task<bool> LoadAsync(CancellationToken cancellationToken)
    {
        Shops = await _accounts.GetShopsAsync(User.AdminScope(), cancellationToken);
        if (Shop != 0 && Shops.All(x => x.OwnerUserId != Shop))
        {
            return false;
        }

        Templates = await _repository.GetTemplatesAsync(Shop, cancellationToken);
        if (Shop == 0)
        {
            return true;
        }

        Account = await _accounts.GetAsync(Shop, cancellationToken);
        if (Account is null || !Account.IsActive)
        {
            MetaError = "Set up and enable this shop's WhatsApp account first.";
            return true;
        }

        if (Account.IsAoc)
        {
            return true;
        }

        try
        {
            MetaTemplates = await _meta.GetTemplatesAsync(Account.BusinessAccountId, Account.AccessToken, cancellationToken);
        }
        catch (MetaApiException ex)
        {
            MetaError = ex.Message;
        }

        return true;
    }

    private static string? CheckMeta(MetaTemplate? meta) =>
        meta is null ? "This shop's WhatsApp account has no template with this name and language."
        : meta.Status != "APPROVED" ? $"Meta status is {meta.Status}, not APPROVED."
        : meta.Unsupported is not null ? $"This template cannot be used: {meta.Unsupported}."
        : null;

    public sealed class TemplateInput
    {
        public long Id { get; set; }

        [Required, StringLength(120), Display(Name = "Name shown to shop owners")]
        public string DisplayName { get; set; } = string.Empty;

        [Required, Display(Name = "Occasion")]
        public string OccasionType { get; set; } = OccasionTypes.Service;

        [Required, StringLength(120), Display(Name = "Meta template name")]
        public string MetaTemplateName { get; set; } = string.Empty;

        [Required, StringLength(10), Display(Name = "Language code")]
        public string LanguageCode { get; set; } = "en";

        [Required]
        public string Category { get; set; } = "MARKETING";

        [StringLength(1024), Display(Name = "Body (same text as approved by Meta)")]
        public string? BodyText { get; set; }

        [StringLength(200), Display(Name = "Variables, in {{1}}, {{2}} order")]
        public string? Variables { get; set; }

        [StringLength(200), Display(Name = "Email subject")]
        public string? EmailSubject { get; set; }

        [Required]
        public string Status { get; set; } = TemplateStatuses.Draft;
    }
}
