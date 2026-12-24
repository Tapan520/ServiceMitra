using ServiceMitra.Models;

namespace ServiceMitra.Reminders;

public interface IReminderDispatcher
{
    Task<DispatchResult> DispatchAsync(ReminderDueItem item, CancellationToken cancellationToken = default);
}
