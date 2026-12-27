using ServiceMitra.Models;

namespace ServiceMitra.Notifications;

public sealed class CustomerMessageService : ICustomerMessageService
{
    private readonly IWhatsAppSender _whatsAppSender;
    private readonly IEmailSender _emailSender;
    private readonly ISmsSender _smsSender;

    public CustomerMessageService(IWhatsAppSender whatsAppSender, IEmailSender emailSender, ISmsSender smsSender)
    {
        _whatsAppSender = whatsAppSender;
        _emailSender = emailSender;
        _smsSender = smsSender;
    }

    public Task<NotificationResult> SendAsync(Customer customer, string channel, string subject, string message, CancellationToken cancellationToken = default)
    {
        var normalizedChannel = string.IsNullOrWhiteSpace(channel)
            ? "whatsapp"
            : channel.Trim().ToLowerInvariant();

        if (normalizedChannel == "whatsapp" && customer.WhatsAppOptOut)
        {
            return Task.FromResult(NotificationResult.Fail("Customer has opted out of WhatsApp messages."));
        }

        return normalizedChannel switch
        {
            "email" => _emailSender.SendAsync(customer.Email ?? string.Empty, subject, message, cancellationToken),
            "sms" => _smsSender.SendAsync(customer.PhoneNumber ?? string.Empty, message, cancellationToken),
            _ => _whatsAppSender.SendAsync(customer.OwnerUserId ?? 0, customer.WhatsAppNumber ?? string.Empty, message, cancellationToken)
        };
    }
}
