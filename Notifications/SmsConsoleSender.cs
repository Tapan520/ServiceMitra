using Microsoft.Extensions.Options;
using ServiceMitra.Repositories;

namespace ServiceMitra.Notifications;

public sealed class SmsConsoleSender : ISmsSender
{
    private readonly SmsOptions _options;
    private readonly ILogger<SmsConsoleSender> _logger;
    private readonly IAdminPanelRepository _adminPanelRepository;

    public SmsConsoleSender(IOptions<SmsOptions> options, ILogger<SmsConsoleSender> logger, IAdminPanelRepository adminPanelRepository)
    {
        _options = options.Value;
        _logger = logger;
        _adminPanelRepository = adminPanelRepository;
    }

    public async Task<NotificationResult> SendAsync(string to, string message, CancellationToken cancellationToken = default)
    {
        var dbSettings = await _adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);
        var useConsoleStub = dbSettings.SmsUseConsoleStub;
        var providerName = string.IsNullOrWhiteSpace(dbSettings.SmsProviderName) ? _options.ProviderName : dbSettings.SmsProviderName;

        if (string.IsNullOrWhiteSpace(to))
        {
            return NotificationResult.Fail("SMS number is missing.");
        }

        if (!useConsoleStub)
        {
            return NotificationResult.Fail($"SMS provider '{providerName}' is configured but implementation is pending.");
        }

        _logger.LogInformation("[SMS Stub] SMS to {To}: {Message}", to, message);
        return NotificationResult.Ok(Guid.NewGuid().ToString("N"));
    }
}
