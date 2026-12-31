using System.Text;
using System.Text.Json;

namespace ServiceMitra.Notifications;

/// <summary>Sends approved templates through AOC Portal (https://developers.aoc-portal.com/whatsapp).</summary>
internal static class AocPortal
{
    public const string DefaultUrl = "https://api.aoc-portal.com/v1/whatsapp";

    /// <summary>Country code and number, digits only; a 10 digit Indian mobile number gets 91.</summary>
    public static string Number(string value)
    {
        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 10 && digits[0] >= '6' ? "91" + digits : digits;
    }

    public static async Task<NotificationResult> SendTemplateAsync(HttpClient httpClient, string url, string apiKey, string from, string to,
        string templateName, string languageCode, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken)
    {
        var payload = new Dictionary<string, object>
        {
            ["from"] = Number(from),
            ["to"] = Number(to),
            ["type"] = "template",
            ["templateName"] = templateName,
            ["language"] = new { code = languageCode },
            ["campaignName"] = templateName
        };
        if (bodyParameters.Count > 0)
        {
            payload["components"] = new { body = new { @params = bodyParameters } };
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.Add("apikey", apiKey);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return Read((int)response.StatusCode, content);
        }
        catch (Exception ex)
        {
            return NotificationResult.Fail(ex.Message);
        }
    }

    // Success looks like {"id":"..","data":[{"recipient":"..","messageId":"..:1"}],"message":"..","error":null}
    private static NotificationResult Read(int status, string content)
    {
        var failure = NotificationResult.Fail($"AOC Portal error: {status} - {content}");
        if (status is < 200 or >= 300)
        {
            return failure;
        }

        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var error) && error.ValueKind is not (JsonValueKind.Null or JsonValueKind.False)
                && error.ToString().Length > 0)
            {
                return failure;
            }

            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0
                && data[0].TryGetProperty("messageId", out var messageId) && messageId.GetString() is { Length: > 0 } id)
            {
                return NotificationResult.Ok(id);
            }

            return failure;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return failure;
        }
    }
}
