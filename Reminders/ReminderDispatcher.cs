using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;

namespace ServiceMitra.Reminders;

public sealed class ReminderDispatcher : IReminderDispatcher
{
    private readonly IWhatsAppSender _whatsAppSender;
    private readonly IEmailSender _emailSender;
    private readonly ISmsSender _smsSender;

    private readonly IMessagingRepository _messagingRepository;
    private readonly ITemplateMessenger _templateMessenger;
    private readonly IMessageGate _gate;

    public ReminderDispatcher(
        IWhatsAppSender whatsAppSender,
        IEmailSender emailSender,
        ISmsSender smsSender,
        IMessagingRepository messagingRepository,
        ITemplateMessenger templateMessenger,
        IMessageGate gate)
    {
        _gate = gate;
        _messagingRepository = messagingRepository;
        _templateMessenger = templateMessenger;
        _whatsAppSender = whatsAppSender;
        _emailSender = emailSender;
        _smsSender = smsSender;
    }

    public async Task<DispatchResult> DispatchAsync(ReminderDueItem item, CancellationToken cancellationToken = default)
    {
        var message = BuildMessage(item);
        if (item.WhatsAppOptOut && string.Equals(item.Channel, "whatsapp", StringComparison.OrdinalIgnoreCase))
        {
            return new DispatchResult
            {
                Destination = item.WhatsAppNumber ?? string.Empty,
                MessageBody = message,
                Error = "Customer has opted out of WhatsApp messages."
            };
        }

        var setting = await _messagingRepository.GetShopSettingAsync(item.OwnerUserId, OccasionTypes.Service, cancellationToken);
        if (setting is not null)
        {
            return await DispatchTemplateAsync(item, setting, cancellationToken);
        }

        // Free text from a shop's number is rejected by Meta, so shops need a template.
        if (item.OwnerUserId != 0 && string.Equals(item.Channel, "whatsapp", StringComparison.OrdinalIgnoreCase))
        {
            return new DispatchResult
            {
                Destination = item.WhatsAppNumber ?? string.Empty,
                MessageBody = message,
                Error = "No approved service template is selected for this shop."
            };
        }

        if (string.Equals(item.Channel, "email", StringComparison.OrdinalIgnoreCase))
        {
            var emailDestination = item.Email ?? string.Empty;
            var subject = BuildSubject(item);
            var emailResult = await _gate.SendAsync(item.CustomerId, item.Channel, false,
                () => _emailSender.SendAsync(emailDestination, subject, message, cancellationToken), cancellationToken);

            return new DispatchResult
            {
                Success = emailResult.Success,
                Destination = emailDestination,
                MessageBody = message,
                Meta = new MessageMeta(null, null, false, subject),
                ProviderMessageId = emailResult.ProviderMessageId,
                Error = emailResult.Error
            };
        }

        if (string.Equals(item.Channel, "sms", StringComparison.OrdinalIgnoreCase))
        {
            var smsDestination = item.PhoneNumber ?? string.Empty;
            var smsResult = await _gate.SendAsync(item.CustomerId, item.Channel, false,
                () => _smsSender.SendAsync(smsDestination, message, cancellationToken), cancellationToken);

            return new DispatchResult
            {
                Success = smsResult.Success,
                Destination = smsDestination,
                MessageBody = message,
                ProviderMessageId = smsResult.ProviderMessageId,
                Error = smsResult.Error
            };
        }

        var destination = item.WhatsAppNumber ?? string.Empty;

        if (!string.Equals(item.Channel, "whatsapp", StringComparison.OrdinalIgnoreCase))
        {
            return new DispatchResult
            {
                Success = false,
                Destination = destination,
                MessageBody = message,
                Error = $"Unsupported channel '{item.Channel}'."
            };
        }

        var result = await _gate.SendAsync(item.CustomerId, item.Channel, false,
            () => _whatsAppSender.SendAsync(item.OwnerUserId, destination, message, cancellationToken), cancellationToken);

        return new DispatchResult
        {
            Success = result.Success,
            Destination = destination,
            MessageBody = message,
            ProviderMessageId = result.ProviderMessageId,
            Error = result.Error
        };
    }

    private async Task<DispatchResult> DispatchTemplateAsync(ReminderDueItem item, ShopOccasionSetting setting, CancellationToken cancellationToken)
    {
        var template = await _messagingRepository.GetTemplateAsync(setting.TemplateId, cancellationToken);
        if (template is null || template.OwnerUserId != item.OwnerUserId || template.Status != TemplateStatuses.Approved)
        {
            return new DispatchResult
            {
                Destination = item.WhatsAppNumber ?? string.Empty,
                MessageBody = BuildMessage(item),
                Error = "The selected service template is no longer approved. Choose another in Message Setup."
            };
        }

        var customer = new Customer
        {
            Id = item.CustomerId,
            OwnerUserId = item.OwnerUserId,
            FullName = item.CustomerName,
            PhoneNumber = item.PhoneNumber,
            WhatsAppNumber = item.WhatsAppNumber,
            Email = item.Email
        };

        var values = new Dictionary<string, string?>
        {
            ["customer_name"] = item.CustomerName,
            ["shop_name"] = await _messagingRepository.GetShopNameAsync(item.OwnerUserId, cancellationToken),
            ["service_type"] = item.ServiceType,
            ["next_service_date"] = item.NextServiceDate?.ToString("dd MMM yyyy"),
            ["occasion_name"] = "Service Reminder",
            ["offer"] = setting.OfferText
        };

        var sent = await _templateMessenger.SendAsync(customer, item.Channel, template, values, cancellationToken);

        return new DispatchResult
        {
            Success = sent.Result.Success,
            Meta = sent.Meta,
            Destination = sent.Destination,
            MessageBody = sent.MessageBody,
            ProviderMessageId = sent.Result.ProviderMessageId,
            Error = sent.Result.Error
        };
    }

    private static string BuildMessage(ReminderDueItem item)
    {
        var nextDate = item.NextServiceDate?.ToString("dd MMM yyyy") ?? "soon";
        return $"Hi {item.CustomerName}, this is a reminder for your upcoming service on {nextDate}. Thank you.";
    }

    private static string BuildSubject(ReminderDueItem item)
    {
        var nextDate = item.NextServiceDate?.ToString("dd MMM yyyy") ?? "upcoming";
        return $"Service Reminder - {nextDate}";
    }
}
