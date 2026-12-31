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

    private readonly IShopWhatsAppRepository _shopAccounts;
    private readonly string _aocUrl;

    public WhatsAppCloudSender(
        HttpClient httpClient,
        IOptions<WhatsAppCloudOptions> options,
        ILogger<WhatsAppCloudSender> logger,
        IAdminPanelRepository adminPanelRepository,
        IShopWhatsAppRepository shopAccounts,
        IConfiguration configuration)
    {
        _aocUrl = configuration["AocPortal:BaseUrl"] is { Length: > 0 } url ? url : AocPortal.DefaultUrl;
        _shopAccounts = shopAccounts;
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _adminPanelRepository = adminPanelRepository;
    }

    public Task<NotificationResult> SendAsync(long ownerUserId, string to, string message, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object>
        {
            ["type"] = "text",
            ["text"] = new { preview_url = false, body = message }
        };

        return PostAsync(ownerUserId, to, payload, message, null, cancellationToken);
    }

    public Task<NotificationResult> SendTemplateAsync(long ownerUserId, string to, string templateName, string languageCode, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default)
    {
        var components = bodyParameters.Count == 0
            ? Array.Empty<object>()
            : new object[] { new { type = "body", parameters = bodyParameters.Select(x => new { type = "text", text = x }).ToArray() } };

        var payload = new Dictionary<string, object>
        {
            ["type"] = "template",
            ["template"] = new { name = templateName, language = new { code = languageCode }, components }
        };

        return PostAsync(ownerUserId, to, payload, $"template {templateName}: {string.Join(" | ", bodyParameters)}",
            (templateName, languageCode, bodyParameters), cancellationToken);
    }

    private async Task<NotificationResult> PostAsync(long ownerUserId, string to, Dictionary<string, object> payload, string logText,
        (string Name, string Language, IReadOnlyList<string> Parameters)? template, CancellationToken cancellationToken)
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
            _logger.LogInformation("[Phase-2 Stub] WhatsApp message (shop {Owner}) to {To}: {Message}", ownerUserId, to, logText);
            return NotificationResult.Ok(Guid.NewGuid().ToString("N"));
        }

        // A shop only ever sends from its own number, never from the platform's.
        if (ownerUserId != 0)
        {
            var account = await _shopAccounts.GetAsync(ownerUserId, cancellationToken);
            if (account is null || !account.IsActive)
            {
                return NotificationResult.Fail("WhatsApp is not set up for this shop. Ask your admin.");
            }

            if (account.IsAoc)
            {
                return template is { } t
                    ? await AocPortal.SendTemplateAsync(_httpClient, _aocUrl, account.AccessToken, account.PhoneNumberId, to, t.Name, t.Language, t.Parameters, cancellationToken)
                    : NotificationResult.Fail("This shop can send approved templates only. Select one in Auto Messages.");
            }

            phoneNumberId = account.PhoneNumberId;
            accessToken = account.AccessToken;
        }

        if (string.IsNullOrWhiteSpace(phoneNumberId) || string.IsNullOrWhiteSpace(accessToken))
        {
            return NotificationResult.Fail("WhatsApp Cloud API settings are not configured.");
        }

        var endpoint = BuildEndpoint(baseUrl!, apiVersion!, phoneNumberId!);
        payload["messaging_product"] = "whatsapp";
        payload["recipient_type"] = "individual";
        payload["to"] = NormalizePhone(to);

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
