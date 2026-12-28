using ServiceMitra.Models;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;

namespace ServiceMitra.Messaging;

public interface IBillSender
{
    Task<NotificationResult> SendAsync(Customer customer, string channel, string? billNumber, decimal amount, DateTime serviceDate, string? customMessage, CancellationToken cancellationToken = default);
}

public sealed class BillSender : IBillSender
{
    private readonly IMessagingRepository _repository;
    private readonly ITemplateMessenger _templates;
    private readonly ICustomerMessageService _messages;

    public BillSender(IMessagingRepository repository, ITemplateMessenger templates, ICustomerMessageService messages)
    {
        _repository = repository;
        _templates = templates;
        _messages = messages;
    }

    public async Task<NotificationResult> SendAsync(Customer customer, string channel, string? billNumber, decimal amount, DateTime serviceDate, string? customMessage, CancellationToken cancellationToken = default)
    {
        var owner = customer.OwnerUserId ?? 0;
        var isWhatsApp = channel == "whatsapp";
        if (isWhatsApp && customer.WhatsAppOptOut)
        {
            return NotificationResult.Fail("Customer has opted out of WhatsApp messages.");
        }

        var setting = await _repository.GetShopSettingAsync(owner, OccasionTypes.Bill, cancellationToken);
        var template = setting is null ? null : await _repository.GetTemplateAsync(setting.TemplateId, cancellationToken);
        if (template is { Status: TemplateStatuses.Approved } && template.OwnerUserId == owner
            && (isWhatsApp || string.IsNullOrWhiteSpace(customMessage)))
        {
            var values = new Dictionary<string, string?>
            {
                ["customer_name"] = customer.FullName,
                ["shop_name"] = await _repository.GetShopNameAsync(owner, cancellationToken),
                ["service_type"] = customer.ServiceType,
                ["bill_number"] = billNumber,
                ["amount"] = amount.ToString("0.00"),
                ["offer"] = setting!.OfferText
            };
            var sent = await _templates.SendAsync(customer, channel, template, values, cancellationToken);
            await LogAsync(customer, channel, sent.Destination, sent.MessageBody, sent.Result, cancellationToken);
            return sent.Result;
        }

        if (isWhatsApp && owner != 0)
        {
            return NotificationResult.Fail("Select an approved bill template in Auto Messages.");
        }

        var text = string.IsNullOrWhiteSpace(customMessage)
            ? $"Hi {customer.FullName}, your service bill is generated. Bill No: {(string.IsNullOrWhiteSpace(billNumber) ? "N/A" : billNumber.Trim())}, Amount: {amount:0.00}, Service Date: {serviceDate:dd MMM yyyy}. Thank you."
            : customMessage.Trim();
        var result = await _messages.SendAsync(customer, channel, "Service Bill", text, cancellationToken);
        var destination = channel switch { "email" => customer.Email, "sms" => customer.PhoneNumber, _ => customer.WhatsAppNumber };
        await LogAsync(customer, channel, destination ?? string.Empty, text, result, cancellationToken);
        return result;
    }

    private Task LogAsync(Customer customer, string channel, string destination, string body, NotificationResult result, CancellationToken cancellationToken) =>
        _repository.LogOutboundAsync(customer.Id, channel, destination, body, result.Success, result.ProviderMessageId, result.Error, cancellationToken);
}
