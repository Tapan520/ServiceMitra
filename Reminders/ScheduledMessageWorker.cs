using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;

namespace ServiceMitra.Reminders;

public sealed class ScheduledMessageWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScheduledMessageWorker> _logger;

    public ScheduledMessageWorker(IServiceScopeFactory scopeFactory, ILogger<ScheduledMessageWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Scheduled message worker run failed.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IScheduledMessageRepository>();
        var messageService = scope.ServiceProvider.GetRequiredService<ICustomerMessageService>();

        var messaging = scope.ServiceProvider.GetRequiredService<IMessagingRepository>();
        var templates = scope.ServiceProvider.GetRequiredService<ITemplateMessenger>();

        var dueItems = await repository.GetDueAsync(DateTime.UtcNow, 50, cancellationToken);
        foreach (var item in dueItems)
        {
            var customer = new Customer
            {
                Id = item.CustomerId,
                OwnerUserId = item.OwnerUserId,
                FullName = item.CustomerName,
                PhoneNumber = item.PhoneNumber,
                WhatsAppNumber = item.WhatsAppNumber,
                Email = item.Email
            };

            var subject = string.IsNullOrWhiteSpace(item.Subject)
                ? item.Title
                : item.Subject;

            NotificationResult result;
            // Schedules without a template are free text, treated as promotional.
            var meta = new MessageMeta(item.TemplateId, null, true, subject);
            var destination = ResolveDestination(item);

            if (item.TemplateId is { } templateId)
            {
                var template = await messaging.GetTemplateAsync(templateId, cancellationToken);
                if (template is null || template.OwnerUserId != item.OwnerUserId || template.Status != TemplateStatuses.Approved)
                {
                    result = NotificationResult.Fail("The template is no longer approved.");
                }
                else
                {
                    var values = new Dictionary<string, string?>
                    {
                        ["customer_name"] = item.CustomerName,
                        ["shop_name"] = await messaging.GetShopNameAsync(item.OwnerUserId, cancellationToken),
                        ["service_type"] = item.ServiceType,
                        ["occasion_name"] = item.Title,
                        ["offer"] = item.OfferText
                    };
                    var sent = await templates.SendAsync(customer, item.Channel, template, values, cancellationToken);
                    result = sent.Result;
                    item.MessageBody = sent.MessageBody;
                    meta = sent.Meta;
                }
            }
            else
            {
                // Schedules created before templates were introduced.
                result = await messageService.SendAsync(customer, item.Channel, subject, item.MessageBody, promotional: true, cancellationToken);
            }

            await messaging.LogOutboundAsync(item.CustomerId, item.Channel, destination, item.MessageBody, result, meta with { Source = $"schedule:{item.Id}" }, cancellationToken);

            if (result.Success)
            {
                await repository.MarkSentAsync(item, destination, result.ProviderMessageId, cancellationToken);
            }
            else if (result.Blocked)
            {
                await repository.MarkBlockedAsync(item, destination, result.Error!, cancellationToken);
            }
            else
            {
                await repository.MarkFailedAsync(
                    item.Id,
                    item.CustomerId,
                    item.Channel,
                    destination,
                    item.MessageBody,
                    result.Error ?? "Unknown scheduled message send error.",
                    cancellationToken);
            }
        }
    }

    private static string ResolveDestination(ScheduledMessageDueItem item)
    {
        return item.Channel.Trim().ToLowerInvariant() switch
        {
            "email" => item.Email ?? string.Empty,
            "sms" => item.PhoneNumber ?? string.Empty,
            _ => item.WhatsAppNumber ?? string.Empty
        };
    }
}
