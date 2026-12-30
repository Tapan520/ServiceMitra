using ServiceMitra.Models;
using ServiceMitra.Notifications;

namespace ServiceMitra.Messaging;

public sealed record TemplateSendResult(NotificationResult Result, string Destination, string MessageBody, MessageMeta Meta);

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

    private readonly IMessageGate _gate;

    public TemplateMessenger(IMessageGate gate, IWhatsAppSender whatsAppSender, IEmailSender emailSender, ISmsSender smsSender)
    {
        _gate = gate;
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

        // Offers and greetings need the customer's agreement; bills and service reminders do not.
        var meta = new MessageMeta(template.Id, parameters.ToArray(), OccasionTypes.Broadcast.Contains(template.OccasionType), template.EmailSubject ?? template.DisplayName);

        string destination;
        Func<Task<NotificationResult>> send;

        switch (channel.Trim().ToLowerInvariant())
        {
            case "email":
                destination = customer.Email ?? string.Empty;
                send = () => _emailSender.SendAsync(destination, template.EmailSubject ?? template.DisplayName, body, cancellationToken);
                break;
            case "sms":
                destination = customer.PhoneNumber ?? string.Empty;
                send = () => _smsSender.SendAsync(destination, body, cancellationToken);
                break;
            case "whatsapp":
                destination = customer.WhatsAppNumber ?? string.Empty;
                send = () => _whatsAppSender.SendTemplateAsync(customer.OwnerUserId ?? 0, destination, template.MetaTemplateName, template.LanguageCode, parameters, cancellationToken);
                break;
            default:
                destination = string.Empty;
                send = () => Task.FromResult(NotificationResult.Fail($"Unsupported channel '{channel}'."));
                break;
        }

        var result = await _gate.SendAsync(customer.Id, channel, meta.Promotional, send, cancellationToken);
        return new TemplateSendResult(result, destination, body, meta);
    }
}
