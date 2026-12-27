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

            var result = await messageService.SendAsync(customer, item.Channel, subject, item.MessageBody, cancellationToken);

            var destination = ResolveDestination(item);

            if (result.Success)
            {
                await repository.MarkSentAsync(item, destination, result.ProviderMessageId, cancellationToken);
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
