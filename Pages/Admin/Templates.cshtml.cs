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

    public TemplatesModel(IMessagingRepository repository)
    {
        _repository = repository;
    }

    public IReadOnlyList<MessageTemplate> Templates { get; private set; } = [];

    [BindProperty]
    public TemplateInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(long? id, CancellationToken cancellationToken)
    {
        Templates = await _repository.GetTemplatesAsync(cancellationToken);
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
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        Templates = await _repository.GetTemplatesAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var template = new MessageTemplate
        {
            Id = Input.Id,
            DisplayName = Input.DisplayName.Trim(),
            OccasionType = Input.OccasionType,
            MetaTemplateName = Input.MetaTemplateName.Trim(),
            LanguageCode = Input.LanguageCode.Trim(),
            Category = Input.Category,
            BodyText = Input.BodyText.Trim(),
            Variables = Input.Variables?.Replace(" ", string.Empty) ?? string.Empty,
            EmailSubject = string.IsNullOrWhiteSpace(Input.EmailSubject) ? null : Input.EmailSubject.Trim(),
            Status = Input.Status
        };

        var errors = TemplateRenderer.Validate(template).ToList();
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

        if (errors.Count > 0)
        {
            errors.ForEach(e => ModelState.AddModelError(string.Empty, e));
            return Page();
        }

        var userId = long.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var value) ? value : (long?)null;
        await _repository.SaveTemplateAsync(template, userId, cancellationToken);
        StatusMessage = "Template saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostStatusAsync(long id, string status, CancellationToken cancellationToken)
    {
        if (!TemplateStatuses.All.Contains(status))
        {
            return BadRequest();
        }

        await _repository.SetTemplateStatusAsync(id, status, cancellationToken);
        StatusMessage = $"Template marked {status}.";
        return RedirectToPage();
    }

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

        [Required, StringLength(1024), Display(Name = "Body (same text as approved by Meta)")]
        public string BodyText { get; set; } = string.Empty;

        [StringLength(200), Display(Name = "Variables, in {{1}}, {{2}} order")]
        public string? Variables { get; set; }

        [StringLength(200), Display(Name = "Email subject")]
        public string? EmailSubject { get; set; }

        [Required]
        public string Status { get; set; } = TemplateStatuses.Draft;
    }
}
