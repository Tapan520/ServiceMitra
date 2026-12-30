using ServiceMitra.Messaging;
using ServiceMitra.Models;

namespace ServiceMitra.Notifications;

public sealed class CustomerMessageService : ICustomerMessageService
{
    private readonly IWhatsAppSender _whatsAppSender;
    private readonly IEmailSender _emailSender;
    private readonly ISmsSender _smsSender;

    private readonly IMessageGate _gate;

    public CustomerMessageService(IMessageGate gate, IWhatsAppSender whatsAppSender, IEmailSender emailSender, ISmsSender smsSender)
    {
        _gate = gate;
        _whatsAppSender = whatsAppSender;
        _emailSender = emailSender;
        _smsSender = smsSender;
    }

    public Task<NotificationResult> SendAsync(Customer customer, string channel, string subject, string message, bool promotional, CancellationToken cancellationToken = default)
    {
        var normalizedChannel = string.IsNullOrWhiteSpace(channel)
            ? "whatsapp"
            : channel.Trim().ToLowerInvariant();

        return _gate.SendAsync(customer.Id, normalizedChannel, promotional, () => normalizedChannel switch
        {
            "email" => _emailSender.SendAsync(customer.Email ?? string.Empty, subject, message, cancellationToken),
            "sms" => _smsSender.SendAsync(customer.PhoneNumber ?? string.Empty, message, cancellationToken),
            _ => _whatsAppSender.SendAsync(customer.OwnerUserId ?? 0, customer.WhatsAppNumber ?? string.Empty, message, cancellationToken)
        }, cancellationToken);
    }
}
