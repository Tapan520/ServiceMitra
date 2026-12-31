using System.Text.Json;
using ServiceMitra.Models;

namespace ServiceMitra.Notifications;

public sealed record AocStatus(string ProviderMessageId, string Status, string? Error, DateTime? StatusUtc);

public sealed record AocCall(AocStatus? Status, InboundWhatsAppMessage? Inbound);

/// <summary>Reads AOC Portal's "message_status" and "message_received" calls.</summary>
public static class AocWebhook
{
    public static AocCall? Parse(string payload, string shopNumber)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            var messageId = Text(root, "messageId");

            if (Text(root, "event") == "message_status" && messageId is not null
                && Item(root, "statuses") is { } status && Text(status, "status") is { } state)
            {
                string? error = null;
                if (Item(status, "error") is { } e)
                {
                    error = string.Join(": ", new[] { Text(e, "code"), Text(e, "title") }.Where(x => !string.IsNullOrWhiteSpace(x)));
                }

                return new AocCall(new AocStatus(messageId, state, error, Time(status)), null);
            }

            if (Text(root, "event") == "message_received" && Item(root, "messages") is { } message)
            {
                var contact = Item(root, "contacts");
                var recipient = contact is { } c ? Text(c, "recipient") : null;
                var from = Text(root, "from");
                // The customer's number is whichever of the two is not the shop's own.
                var customer = recipient is not null && AocPortal.Number(recipient) != shopNumber ? recipient : from;
                if (customer is null)
                {
                    return null;
                }

                return new AocCall(null, new InboundWhatsAppMessage
                {
                    ProviderMessageId = messageId,
                    WaId = AocPortal.Number(customer),
                    FromNumber = AocPortal.Number(customer),
                    ProfileName = contact is { } p ? Text(p, "profileName") : null,
                    MessageType = Text(message, "type") ?? "text",
                    MessageText = Item(message, "text") is { } t ? Text(t, "body") : null,
                    MessageUtc = Time(message)
                });
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
        }

        return null;
    }

    // An object, or the first entry when it arrives as a list.
    private static JsonElement? Item(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            value = value.EnumerateArray().FirstOrDefault();
        }

        return value.ValueKind == JsonValueKind.Object ? value : null;
    }

    private static string? Text(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null
            }
            : null;

    // Unix time in seconds or milliseconds.
    private static DateTime? Time(JsonElement parent) =>
        long.TryParse(Text(parent, "timestamp"), out var n) && n is > 0 and < 100_000_000_000_000
            ? (n > 100_000_000_000 ? DateTimeOffset.FromUnixTimeMilliseconds(n) : DateTimeOffset.FromUnixTimeSeconds(n)).UtcDateTime
            : null;
}
