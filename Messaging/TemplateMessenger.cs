using ServiceMitra.Models;
using ServiceMitra.Notifications;

namespace ServiceMitra.Messaging;

public sealed record TemplateSendResult(NotificationResult Result, string Destination, string MessageBody);

public interface ITemplateMessenger
{
    Task<TemplateSendResult> SendAsync(
        Customer customer,
        string channel,
        MessageTemplate template,
        IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken = default);
}

public sealed class TemplateMessenger : ITemplateMessenger
{
    private readonly IWhatsAppSender _whatsAppSender;
    private readonly IEmailSender _emailSender;
    private readonly ISmsSender _smsSender;

    public TemplateMessenger(IWhatsAppSender whatsAppSender, IEmailSender emailSender, ISmsSender smsSender)
    {
        _whatsAppSender = whatsAppSender;
        _emailSender = emailSender;
        _smsSender = smsSender;
    }

    public async Task<TemplateSendResult> SendAsync(
        Customer customer,
        string channel,
        MessageTemplate template,
        IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken = default)
    {
        var parameters = TemplateRenderer.BuildParameters(template, values);
        var body = TemplateRenderer.Render(template.BodyText, parameters);

        string destination;
        NotificationResult result;

        switch (channel.Trim().ToLowerInvariant())
        {
            case "email":
                destination = customer.Email ?? string.Empty;
                result = await _emailSender.SendAsync(destination, template.EmailSubject ?? template.DisplayName, body, cancellationToken);
                break;
            case "sms":
                destination = customer.PhoneNumber ?? string.Empty;
                result = await _smsSender.SendAsync(destination, body, cancellationToken);
                break;
            case "whatsapp":
                destination = customer.WhatsAppNumber ?? string.Empty;
                result = await _whatsAppSender.SendTemplateAsync(customer.OwnerUserId ?? 0, destination, template.MetaTemplateName, template.LanguageCode, parameters, cancellationToken);
                break;
            default:
                destination = string.Empty;
                result = NotificationResult.Fail($"Unsupported channel '{channel}'.");
                break;
        }

        return new TemplateSendResult(result, destination, body);
    }
}
