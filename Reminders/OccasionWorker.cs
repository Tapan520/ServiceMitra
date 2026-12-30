using Microsoft.Extensions.Options;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;

namespace ServiceMitra.Reminders;

/// <summary>Sends birthday, anniversary and special-occasion greetings on the day.</summary>
public sealed class OccasionWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OccasionWorker> _logger;
    private readonly TimeZoneInfo _timeZone;

    public OccasionWorker(IServiceScopeFactory scopeFactory, IOptions<MessagingOptions> options, ILogger<OccasionWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Occasion worker run failed.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var messaging = scope.ServiceProvider.GetRequiredService<IMessagingRepository>();
        var customers = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
        var messenger = scope.ServiceProvider.GetRequiredService<ITemplateMessenger>();

        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone);
        var today = now.Date;
        var jobs = new List<Job>();

        foreach (var s in await messaging.GetEnabledOccasionSettingsAsync(cancellationToken))
        {
            if (now.TimeOfDay < s.SendTime)
            {
                continue;
            }

            var isBirthday = s.OccasionType == OccasionTypes.Birthday;
            jobs.Add(new Job(
                s.OwnerUserId, s.OccasionType, s.TemplateId, Channels(s.SendWhatsApp, s.SendSms, s.SendEmail),
                isBirthday ? "Birthday" : "Anniversary", s.OfferText,
                c => IsSameDay(isBirthday ? c.DateOfBirth : c.AnniversaryDate, today)));
        }

        foreach (var o in await messaging.GetSpecialOccasionsAsync(null, cancellationToken))
        {
            var due = o.RepeatsYearly ? IsSameDay(o.OccasionDate, today) : o.OccasionDate.Date == today;
            if (due && now.TimeOfDay >= o.SendTime)
            {
                jobs.Add(new Job(
                    o.OwnerUserId, $"festival:{o.Id}", o.TemplateId, Channels(o.SendWhatsApp, o.SendSms, o.SendEmail),
                    o.Title, o.OfferText, _ => true));
            }
        }

        if (jobs.Count == 0)
        {
            return;
        }

        var accounts = scope.ServiceProvider.GetRequiredService<IShopWhatsAppRepository>();
        var testMode = (await scope.ServiceProvider.GetRequiredService<IAdminPanelRepository>()
            .GetIntegrationSettingsAsync(cancellationToken)).WhatsAppUseConsoleStub;
        var allCustomers = await customers.GetAllAsync(null, cancellationToken);

        foreach (var job in jobs)
        {
            var template = await messaging.GetTemplateAsync(job.TemplateId, cancellationToken);
            if (template is null || template.OwnerUserId != job.OwnerUserId || template.Status != TemplateStatuses.Approved)
            {
                _logger.LogWarning("Skipping {Key} for owner {Owner}: the selected template is not approved.", job.Key, job.OwnerUserId);
                continue;
            }

            var shopName = await messaging.GetShopNameAsync(job.OwnerUserId, cancellationToken);
            // Without its own account a shop's WhatsApp is skipped, unclaimed, so it can still go out later today.
            var whatsAppReady = job.OwnerUserId == 0 || testMode
                || await accounts.GetAsync(job.OwnerUserId, cancellationToken) is { IsActive: true };
            // Greetings are promotional: only customers who agreed.
            var audience = allCustomers.Where(c => (c.OwnerUserId ?? 0) == job.OwnerUserId && c.MarketingConsent && job.IsDue(c));

            foreach (var customer in audience)
            {
                var values = new Dictionary<string, string?>
                {
                    ["customer_name"] = customer.FullName,
                    ["shop_name"] = shopName,
                    ["service_type"] = customer.ServiceType,
                    ["occasion_name"] = job.OccasionName,
                    ["offer"] = job.OfferText
                };

                foreach (var channel in job.Channels)
                {
                    if (!HasDestination(customer, channel)
                        || (channel == "whatsapp" && !whatsAppReady)
                        || !await messaging.TryClaimOccasionAsync(customer.Id, job.Key, today.Year, channel, cancellationToken))
                    {
                        continue;
                    }

                    var sent = await messenger.SendAsync(customer, channel, template, values, cancellationToken);
                    await messaging.CompleteOccasionAsync(
                        customer.Id, job.Key, today.Year, channel, sent.Destination, sent.MessageBody,
                        sent.Result, sent.Meta, cancellationToken);
                }
            }
        }
    }

    private static List<string> Channels(bool whatsApp, bool sms, bool email)
    {
        var channels = new List<string>();
        if (whatsApp) channels.Add("whatsapp");
        if (sms) channels.Add("sms");
        if (email) channels.Add("email");
        return channels;
    }

    private static bool HasDestination(Customer customer, string channel) => channel switch
    {
        "whatsapp" => !customer.WhatsAppOptOut && !string.IsNullOrWhiteSpace(customer.WhatsAppNumber),
        "sms" => !string.IsNullOrWhiteSpace(customer.PhoneNumber),
        _ => !string.IsNullOrWhiteSpace(customer.Email)
    };

    // 29 February is celebrated on 28 February in non-leap years.
    internal static bool IsSameDay(DateTime? date, DateTime today)
    {
        if (date is not { } d)
        {
            return false;
        }

        var day = d is { Month: 2, Day: 29 } && !DateTime.IsLeapYear(today.Year) ? 28 : d.Day;
        return d.Month == today.Month && day == today.Day;
    }

    private sealed record Job(
        long OwnerUserId,
        string Key,
        long TemplateId,
        IReadOnlyList<string> Channels,
        string OccasionName,
        string? OfferText,
        Func<Customer, bool> IsDue);
}
