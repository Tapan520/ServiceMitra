using Microsoft.Extensions.Options;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;

namespace ServiceMitra.Messaging;

/// <summary>Every message to a customer goes through here: opt-out, consent and the shop's monthly limit.</summary>
public interface IMessageGate
{
    Task<NotificationResult> SendAsync(long customerId, string channel, bool promotional, Func<Task<NotificationResult>> send, CancellationToken cancellationToken = default);

    /// <summary>The current month, such as 2026-12, in the shop's time zone.</summary>
    string CurrentPeriod { get; }
}

public sealed class MessageGate : IMessageGate
{
    private readonly IMessageControlRepository _repository;
    private readonly TimeZoneInfo _timeZone;

    public MessageGate(IMessageControlRepository repository, IOptions<MessagingOptions> options)
    {
        _repository = repository;
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
    }

    public string CurrentPeriod => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    public async Task<NotificationResult> SendAsync(long customerId, string channel, bool promotional, Func<Task<NotificationResult>> send, CancellationToken cancellationToken = default)
    {
        var customer = await _repository.GetSendStateAsync(customerId, cancellationToken);
        if (customer is null)
        {
            return NotificationResult.Block("Customer no longer exists.");
        }

        var normalized = (channel ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized is not ("email" or "sms") && customer.Value.OptedOut)
        {
            return NotificationResult.Block("Customer has opted out of WhatsApp messages.");
        }

        if (promotional && !customer.Value.Consent)
        {
            return NotificationResult.Block("Customer has not agreed to receive offers and greetings.");
        }

        // Email has no per-message charge, and platform messages belong to no shop.
        var owner = customer.Value.OwnerUserId;
        var counted = owner != 0 && normalized != "email";
        var period = CurrentPeriod;
        if (counted && !await _repository.TryReserveAsync(owner, period, cancellationToken))
        {
            return NotificationResult.Block("Monthly message limit reached. Ask your admin to raise it.");
        }

        var sent = false;
        try
        {
            var result = await send();
            sent = result.Success;
            return result;
        }
        finally
        {
            if (counted && !sent)
            {
                await _repository.ReleaseAsync(owner, period, CancellationToken.None);
            }
        }
    }
}
