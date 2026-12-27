namespace ServiceMitra.Notifications;

public sealed class WhatsAppConsoleSender : IWhatsAppSender
{
    private readonly ILogger<WhatsAppConsoleSender> _logger;

    public WhatsAppConsoleSender(ILogger<WhatsAppConsoleSender> logger)
    {
        _logger = logger;
    }

    public Task<NotificationResult> SendAsync(long ownerUserId, string to, string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(to))
        {
            return Task.FromResult(NotificationResult.Fail("WhatsApp number is missing."));
        }

        _logger.LogInformation("[Phase-1 Stub] WhatsApp message to {To}: {Message}", to, message);
        return Task.FromResult(NotificationResult.Ok(Guid.NewGuid().ToString("N")));
    }

    public Task<NotificationResult> SendTemplateAsync(long ownerUserId, string to, string templateName, string languageCode, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default)
    {
        return SendAsync(ownerUserId, to, $"template {templateName} ({languageCode}): {string.Join(" | ", bodyParameters)}", cancellationToken);
    }
}
