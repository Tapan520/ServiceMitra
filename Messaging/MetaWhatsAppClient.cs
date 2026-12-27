using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ServiceMitra.Notifications;
using ServiceMitra.Repositories;

namespace ServiceMitra.Messaging;

public sealed record MetaPhoneNumber(string? DisplayNumber, string? VerifiedName, string? QualityRating);

public sealed record MetaTemplate(string Name, string Language, string Status, string Category, string Body, string? Unsupported);

public sealed class MetaApiException(string message) : Exception(message);

public interface IMetaWhatsAppClient
{
    /// <summary>Confirms the token can use the number and that the number belongs to the business account.</summary>
    Task<MetaPhoneNumber> CheckAccountAsync(string phoneNumberId, string businessAccountId, string accessToken, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MetaTemplate>> GetTemplatesAsync(string businessAccountId, string accessToken, CancellationToken cancellationToken = default);
}

public sealed class MetaWhatsAppClient : IMetaWhatsAppClient
{
    private readonly HttpClient _httpClient;
    private readonly WhatsAppCloudOptions _options;
    private readonly IAdminPanelRepository _adminPanelRepository;

    public MetaWhatsAppClient(HttpClient httpClient, IOptions<WhatsAppCloudOptions> options, IAdminPanelRepository adminPanelRepository)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _adminPanelRepository = adminPanelRepository;
    }

    public async Task<MetaPhoneNumber> CheckAccountAsync(string phoneNumberId, string businessAccountId, string accessToken, CancellationToken cancellationToken = default)
    {
        using var phone = await GetAsync($"{phoneNumberId}?fields=display_phone_number,verified_name,quality_rating", accessToken, cancellationToken);
        var numbers = await GetAllAsync($"{businessAccountId}/phone_numbers?fields=id", accessToken, cancellationToken);
        if (!numbers.Any(x => Text(x, "id") == phoneNumberId))
        {
            throw new MetaApiException("This phone number ID does not belong to the WhatsApp Business Account ID entered.");
        }

        var root = phone.RootElement;
        return new MetaPhoneNumber(Text(root, "display_phone_number"), Text(root, "verified_name"), Text(root, "quality_rating"));
    }

    public async Task<IReadOnlyList<MetaTemplate>> GetTemplatesAsync(string businessAccountId, string accessToken, CancellationToken cancellationToken = default)
    {
        var items = await GetAllAsync($"{businessAccountId}/message_templates?fields=name,language,status,category,components", accessToken, cancellationToken);
        return items.Select(Parse).ToList();
    }

    private static MetaTemplate Parse(JsonElement item)
    {
        var body = string.Empty;
        string? unsupported = null;

        if (item.TryGetProperty("components", out var components))
        {
            foreach (var component in components.EnumerateArray())
            {
                switch (Text(component, "type"))
                {
                    case "BODY":
                        body = Text(component, "text") ?? string.Empty;
                        break;
                    case "HEADER" when Text(component, "format") != "TEXT" || Text(component, "text")?.Contains("{{") == true:
                        unsupported = "media or variable headers are not supported";
                        break;
                    case "BUTTONS" when component.GetRawText().Contains("{{"):
                        unsupported = "buttons with variables are not supported";
                        break;
                }
            }
        }

        return new MetaTemplate(
            Text(item, "name") ?? string.Empty,
            Text(item, "language") ?? string.Empty,
            Text(item, "status") ?? string.Empty,
            Text(item, "category") ?? string.Empty,
            body,
            unsupported);
    }

    private async Task<List<JsonElement>> GetAllAsync(string path, string accessToken, CancellationToken cancellationToken)
    {
        var all = new List<JsonElement>();
        string? after = null;

        for (var page = 0; page < 20; page++)
        {
            var url = $"{path}&limit=100" + (after is null ? string.Empty : $"&after={Uri.EscapeDataString(after)}");
            using var doc = await GetAsync(url, accessToken, cancellationToken);
            var root = doc.RootElement;
            if (root.TryGetProperty("data", out var data))
            {
                all.AddRange(data.EnumerateArray().Select(x => x.Clone()));
            }

            // "next" is present only when another page exists.
            after = root.TryGetProperty("paging", out var paging) && paging.TryGetProperty("next", out _)
                && paging.TryGetProperty("cursors", out var cursors)
                    ? Text(cursors, "after")
                    : null;

            if (after is null)
            {
                break;
            }
        }

        return all;
    }

    private async Task<JsonDocument> GetAsync(string path, string accessToken, CancellationToken cancellationToken)
    {
        var settings = await _adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);
        var baseUrl = string.IsNullOrWhiteSpace(settings.WhatsAppBaseUrl) ? _options.BaseUrl : settings.WhatsAppBaseUrl;
        var version = string.IsNullOrWhiteSpace(settings.WhatsAppApiVersion) ? _options.ApiVersion : settings.WhatsAppApiVersion;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl.TrimEnd('/')}/{version}/{path}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (response.IsSuccessStatusCode)
            {
                return doc;
            }

            var message = doc.RootElement.TryGetProperty("error", out var error) ? Text(error, "message") : null;
            doc.Dispose();
            throw new MetaApiException($"Meta rejected the request ({(int)response.StatusCode}): {message ?? "no details"}");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new MetaApiException($"Could not reach Meta: {ex.Message}");
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
