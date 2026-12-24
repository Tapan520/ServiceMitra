using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ServiceMitra.Repositories;

namespace ServiceMitra.Notifications;

public sealed class WhatsAppCloudSender : IWhatsAppSender
{
    private readonly HttpClient _httpClient;
    private readonly WhatsAppCloudOptions _options;
    private readonly ILogger<WhatsAppCloudSender> _logger;
    private readonly IAdminPanelRepository _adminPanelRepository;

    public WhatsAppCloudSender(
        HttpClient httpClient,
        IOptions<WhatsAppCloudOptions> options,
        ILogger<WhatsAppCloudSender> logger,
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

        var useConsoleStub = dbSettings.WhatsAppUseConsoleStub;
        var baseUrl = string.IsNullOrWhiteSpace(dbSettings.WhatsAppBaseUrl) ? _options.BaseUrl : dbSettings.WhatsAppBaseUrl;
        var apiVersion = string.IsNullOrWhiteSpace(dbSettings.WhatsAppApiVersion) ? _options.ApiVersion : dbSettings.WhatsAppApiVersion;
        var phoneNumberId = string.IsNullOrWhiteSpace(dbSettings.WhatsAppPhoneNumberId) ? _options.PhoneNumberId : dbSettings.WhatsAppPhoneNumberId;
        var accessToken = string.IsNullOrWhiteSpace(dbSettings.WhatsAppAccessToken) ? _options.AccessToken : dbSettings.WhatsAppAccessToken;

        if (string.IsNullOrWhiteSpace(to))
        {
            return NotificationResult.Fail("WhatsApp number is missing.");
        }

        if (useConsoleStub)
        {
            _logger.LogInformation("[Phase-2 Stub] WhatsApp message to {To}: {Message}", to, message);
            return NotificationResult.Ok(Guid.NewGuid().ToString("N"));
        }

        if (string.IsNullOrWhiteSpace(phoneNumberId) || string.IsNullOrWhiteSpace(accessToken))
        {
            return NotificationResult.Fail("WhatsApp Cloud API settings are not configured.");
        }

        var endpoint = BuildEndpoint(baseUrl!, apiVersion!, phoneNumberId!);
        var payload = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = NormalizePhone(to),
            type = "text",
            text = new
            {
                preview_url = false,
                body = message
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return NotificationResult.Fail($"WhatsApp API error: {(int)response.StatusCode} - {content}");
            }

            var providerMessageId = ParseMessageId(content) ?? Guid.NewGuid().ToString("N");
            return NotificationResult.Ok(providerMessageId);
        }
        catch (Exception ex)
        {
            return NotificationResult.Fail(ex.Message);
        }
    }

    private static string BuildEndpoint(string baseUrl, string apiVersion, string phoneNumberId)
    {
        var normalizedBaseUrl = baseUrl.TrimEnd('/');
        return $"{normalizedBaseUrl}/{apiVersion}/{phoneNumberId}/messages";
    }

    private static string NormalizePhone(string value)
    {
        return value.Replace(" ", string.Empty).Replace("+", string.Empty).Trim();
    }

    private static string? ParseMessageId(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var messages = doc.RootElement.GetProperty("messages");
            if (messages.GetArrayLength() > 0)
            {
                return messages[0].GetProperty("id").GetString();
            }
        }
        catch
        {
        }

        return null;
    }
}
