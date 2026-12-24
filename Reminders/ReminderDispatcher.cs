using ServiceMitra.Models;
using ServiceMitra.Notifications;

namespace ServiceMitra.Reminders;

public sealed class ReminderDispatcher : IReminderDispatcher
{
    private readonly IWhatsAppSender _whatsAppSender;
    private readonly IEmailSender _emailSender;
    private readonly ISmsSender _smsSender;

    public ReminderDispatcher(IWhatsAppSender whatsAppSender, IEmailSender emailSender, ISmsSender smsSender)
    {
        _whatsAppSender = whatsAppSender;
        _emailSender = emailSender;
        _smsSender = smsSender;
    }

    public async Task<DispatchResult> DispatchAsync(ReminderDueItem item, CancellationToken cancellationToken = default)
    {
        var message = BuildMessage(item);
        if (string.Equals(item.Channel, "email", StringComparison.OrdinalIgnoreCase))
        {
            var emailDestination = item.Email ?? string.Empty;
            var subject = BuildSubject(item);
            var emailResult = await _emailSender.SendAsync(emailDestination, subject, message, cancellationToken);

            return new DispatchResult
            {
                Success = emailResult.Success,
                Destination = emailDestination,
                MessageBody = message,
                ProviderMessageId = emailResult.ProviderMessageId,
                Error = emailResult.Error
            };
        }

        if (string.Equals(item.Channel, "sms", StringComparison.OrdinalIgnoreCase))
        {
            var smsDestination = item.PhoneNumber ?? string.Empty;
            var smsResult = await _smsSender.SendAsync(smsDestination, message, cancellationToken);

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

        var result = await _whatsAppSender.SendAsync(destination, message, cancellationToken);

        return new DispatchResult
        {
            Success = result.Success,
            Destination = destination,
            MessageBody = message,
            ProviderMessageId = result.ProviderMessageId,
            Error = result.Error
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
