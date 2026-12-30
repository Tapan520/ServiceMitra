using ServiceMitra.Models;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;

namespace ServiceMitra.Messaging;

public interface IMessageResender
{
    Task<NotificationResult> ResendAsync(long outboundId, long ownerUserId, CancellationToken cancellationToken = default);
}

public sealed class MessageResender : IMessageResender
{
    private readonly IMessageControlRepository _control;
    private readonly IMessagingRepository _messaging;
    private readonly ICustomerRepository _customers;
    private readonly IMessageGate _gate;
    private readonly IWhatsAppSender _whatsApp;
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;

    public MessageResender(IMessageControlRepository control, IMessagingRepository messaging, ICustomerRepository customers,
        IMessageGate gate, IWhatsAppSender whatsApp, IEmailSender email, ISmsSender sms)
    {
        _control = control;
        _messaging = messaging;
        _customers = customers;
        _gate = gate;
        _whatsApp = whatsApp;
        _email = email;
        _sms = sms;
    }

    public async Task<NotificationResult> ResendAsync(long outboundId, long ownerUserId, CancellationToken cancellationToken = default)
    {
        var item = await _control.ClaimResendAsync(outboundId, ownerUserId, cancellationToken);
        if (item is null)
        {
            return NotificationResult.Fail("This message cannot be resent, or was already resent.");
        }

        var attempted = false;
        try
        {
            var customer = await _customers.GetByIdAsync(item.CustomerId, ownerUserId, cancellationToken);
            if (customer is null)
            {
                return NotificationResult.Fail("Customer not found.");
            }

            // The number or address as it is now, in case it has been corrected.
            var destination = item.Channel switch
            {
                "email" => customer.Email,
                "sms" => customer.PhoneNumber,
                _ => customer.WhatsAppNumber
            };
            if (string.IsNullOrWhiteSpace(destination))
            {
                return NotificationResult.Fail("Add the customer's number or email first.");
            }

            Func<Task<NotificationResult>> send;
            if (item.Channel == "email")
            {
                send = () => _email.SendAsync(destination, item.Meta.Subject ?? "Message", item.MessageBody, cancellationToken);
            }
            else if (item.Channel == "sms")
            {
                send = () => _sms.SendAsync(destination, item.MessageBody, cancellationToken);
            }
            else if (item.Meta.TemplateId is { } templateId)
            {
                var template = await _messaging.GetTemplateAsync(templateId, cancellationToken);
                if (template is null || template.OwnerUserId != ownerUserId || template.Status != TemplateStatuses.Approved)
                {
                    return NotificationResult.Fail("The template is no longer approved.");
                }

                send = () => _whatsApp.SendTemplateAsync(ownerUserId, destination, template.MetaTemplateName, template.LanguageCode, item.Meta.Parameters ?? [], cancellationToken);
            }
            else
            {
                return NotificationResult.Fail("This message cannot be resent.");
            }

            var result = await _gate.SendAsync(customer.Id, item.Channel, item.Meta.Promotional, send, cancellationToken);
            if (result.Blocked)
            {
                return result;
            }

            attempted = true;
            await _messaging.LogOutboundAsync(customer.Id, item.Channel, destination, item.MessageBody, result, item.Meta, CancellationToken.None);
            if (result.Success && item.Meta.Source is { } source)
            {
                await _control.CancelRetryAsync(customer.Id, item.Channel, source, CancellationToken.None);
            }

            return result;
        }
        finally
        {
            // Nothing went to the provider, so the button stays.
            if (!attempted)
            {
                await _control.UndoResendClaimAsync(item.Id, CancellationToken.None);
            }
        }
    }
}
