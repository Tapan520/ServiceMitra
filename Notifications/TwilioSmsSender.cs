using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Options;
using ServiceMitra.Repositories;

namespace ServiceMitra.Notifications;

public sealed class TwilioSmsSender : ISmsSender
{
    private readonly HttpClient _httpClient;
    private readonly SmsOptions _options;
    private readonly ILogger<TwilioSmsSender> _logger;
    private readonly IAdminPanelRepository _adminPanelRepository;

    public TwilioSmsSender(
        HttpClient httpClient,
        IOptions<SmsOptions> options,
        ILogger<TwilioSmsSender> logger,
        IAdminPanelRepository adminPanelRepository)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _adminPanelRepository = adminPanelRepository;
    }

    public async Task<NotificationResult> SendAsync(string to, string message, CancellationToken cancellationToken = default)
    {
        var dbSettings = await _adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);

        var useConsoleStub = dbSettings.SmsUseConsoleStub;
        var providerName = string.IsNullOrWhiteSpace(dbSettings.SmsProviderName) ? _options.ProviderName : dbSettings.SmsProviderName;
        var baseUrl = string.IsNullOrWhiteSpace(dbSettings.SmsBaseUrl) ? _options.BaseUrl : dbSettings.SmsBaseUrl;
        var accountSid = string.IsNullOrWhiteSpace(dbSettings.SmsAccountSid) ? _options.AccountSid : dbSettings.SmsAccountSid;
        var authToken = string.IsNullOrWhiteSpace(dbSettings.SmsAuthToken) ? _options.AuthToken : dbSettings.SmsAuthToken;
        var fromNumber = string.IsNullOrWhiteSpace(dbSettings.SmsFromNumber) ? _options.FromNumber : dbSettings.SmsFromNumber;

        if (string.IsNullOrWhiteSpace(to))
        {
            return NotificationResult.Fail("SMS number is missing.");
        }

        if (useConsoleStub)
        {
            _logger.LogInformation("[SMS Stub] SMS to {To}: {Message}", to, message);
            return NotificationResult.Ok(Guid.NewGuid().ToString("N"));
        }

        if (!string.Equals(providerName, "twilio", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationResult.Fail($"Unsupported SMS provider '{providerName}'.");
        }

        if (string.IsNullOrWhiteSpace(accountSid) || string.IsNullOrWhiteSpace(authToken) || string.IsNullOrWhiteSpace(fromNumber))
        {
            return NotificationResult.Fail("Twilio SMS settings are not configured.");
        }

        var endpoint = $"{baseUrl!.TrimEnd('/')}/2010-04-01/Accounts/{accountSid}/Messages.json";
        var form = new Dictionary<string, string>
        {
            ["To"] = NormalizePhone(to),
            ["From"] = fromNumber!,
            ["Body"] = message
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent(form)
        };

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{accountSid}:{authToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return NotificationResult.Fail($"Twilio API error: {(int)response.StatusCode} - {content}");
            }

            var sid = ExtractTwilioSid(content);
            return NotificationResult.Ok(sid ?? Guid.NewGuid().ToString("N"));
        }
        catch (Exception ex)
        {
            return NotificationResult.Fail(ex.Message);
        }
    }

    private static string NormalizePhone(string value)
    {
        var compact = value.Replace(" ", string.Empty).Trim();
        return compact.StartsWith('+') ? compact : $"+{compact}";
    }

    private static string? ExtractTwilioSid(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("sid", out var sidEl)
                ? sidEl.GetString()
                : null;
        }
        catch
        {
            return null;
        }
    }
}
