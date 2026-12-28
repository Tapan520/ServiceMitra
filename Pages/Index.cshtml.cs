using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages;

public class IndexModel : PageModel
{
    private readonly ILogger<IndexModel> _logger;
    private readonly IDashboardRepository _dashboardRepository;

    public IndexModel(ILogger<IndexModel> logger, IDashboardRepository dashboardRepository)
    {
        _logger = logger;
        _dashboardRepository = dashboardRepository;
    }

    // Shop owners see only their own figures.
    private long? OwnerScope =>
        User.IsInRole(AppRoles.ShopOwner) || User.IsInRole(AppRoles.Customer) ? User.UserId() ?? 0 : null;

    public DashboardSummary Summary { get; private set; } = new();

    public int ReminderTotal => Summary.PendingReminders + Summary.SentReminders + Summary.FailedReminders;
    public int PendingPercent => ToPercent(Summary.PendingReminders, ReminderTotal);
    public int SentPercent => ToPercent(Summary.SentReminders, ReminderTotal);
    public int FailedPercent => ToPercent(Summary.FailedReminders, ReminderTotal);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Summary = await _dashboardRepository.GetSummaryAsync(OwnerScope, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Dashboard metrics could not be loaded.");
            Summary = new DashboardSummary();
        }
    }

    private static int ToPercent(int value, int total)
    {
        if (total <= 0)
        {
            return 0;
        }

        return (int)Math.Round((double)value * 100 / total);
    }
}
