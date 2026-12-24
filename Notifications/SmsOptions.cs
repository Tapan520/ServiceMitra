namespace ServiceMitra.Notifications;

public sealed class SmsOptions
{
    public bool UseConsoleStub { get; set; } = true;
    public string ProviderName { get; set; } = "twilio";
    public string BaseUrl { get; set; } = "https://api.twilio.com";
    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string FromNumber { get; set; } = string.Empty;
}
