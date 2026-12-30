using ServiceMitra.Repositories;

namespace ServiceMitra.Reminders;

public sealed class ReminderWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReminderWorker> _logger;

    public ReminderWorker(IServiceScopeFactory scopeFactory, ILogger<ReminderWorker> logger)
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
                _logger.LogError(ex, "Reminder worker run failed.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IReminderRepository>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IReminderDispatcher>();

        var dueItems = await repository.GetDueAsync(DateTime.UtcNow, 25, cancellationToken);
        foreach (var item in dueItems)
        {
            var dispatch = await dispatcher.DispatchAsync(item, cancellationToken);
            if (dispatch.Success)
            {
                await repository.MarkSentAsync(
                    item.ScheduleId,
                    item.CustomerId,
                    item.Channel,
                    dispatch.Destination,
                    dispatch.MessageBody,
                    dispatch.ProviderMessageId,
                    dispatch.Meta,
                    cancellationToken);
            }
            else
            {
                await repository.MarkFailedAsync(
                    item.ScheduleId,
                    item.CustomerId,
                    item.Channel,
                    dispatch.Destination,
                    dispatch.MessageBody,
                    dispatch.Error ?? "Unknown reminder dispatch error.",
                    dispatch.Meta,
                    cancellationToken);
            }
        }
    }
}
