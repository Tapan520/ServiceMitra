using ServiceMitra.Models;
using ServiceMitra.Notifications;

namespace ServiceMitra.Tests.Notifications;

public sealed class CustomerMessageServiceTests
{
    [Fact]
    public async Task SendAsync_ReturnsFail_WhenWhatsAppOptedOut()
    {
        var whatsApp = new FakeWhatsAppSender();
        var email = new FakeEmailSender();
        var sms = new FakeSmsSender();
        var service = new CustomerMessageService(whatsApp, email, sms);

        var customer = new Customer { WhatsAppOptOut = true, WhatsAppNumber = "999" };

        var result = await service.SendAsync(customer, "whatsapp", "subject", "hello");

        Assert.False(result.Success);
        Assert.Equal("Customer has opted out of WhatsApp messages.", result.Error);
        Assert.Equal(0, whatsApp.SendCalls);
    }

    [Fact]
    public async Task SendAsync_UsesEmailSender_ForEmailChannel()
    {
        var whatsApp = new FakeWhatsAppSender();
        var email = new FakeEmailSender();
        var sms = new FakeSmsSender();
        var service = new CustomerMessageService(whatsApp, email, sms);

        var customer = new Customer { Email = "user@example.com" };

        var result = await service.SendAsync(customer, "email", "Invoice", "Body");

        Assert.True(result.Success);
        Assert.Equal("email-1", result.ProviderMessageId);
        Assert.Equal(1, email.SendCalls);
        Assert.Equal("user@example.com", email.LastTo);
        Assert.Equal("Invoice", email.LastSubject);
    }

    [Fact]
    public async Task SendAsync_UsesSmsSender_ForSmsChannel()
    {
        var whatsApp = new FakeWhatsAppSender();
        var email = new FakeEmailSender();
        var sms = new FakeSmsSender();
        var service = new CustomerMessageService(whatsApp, email, sms);

        var customer = new Customer { PhoneNumber = "1234567890" };

        var result = await service.SendAsync(customer, "sms", "ignored", "Hello SMS");

        Assert.True(result.Success);
        Assert.Equal("sms-1", result.ProviderMessageId);
        Assert.Equal(1, sms.SendCalls);
        Assert.Equal("1234567890", sms.LastTo);
        Assert.Equal("Hello SMS", sms.LastMessage);
    }

    [Fact]
    public async Task SendAsync_DefaultsToWhatsApp_WhenChannelIsEmpty()
    {
        var whatsApp = new FakeWhatsAppSender();
        var email = new FakeEmailSender();
        var sms = new FakeSmsSender();
        var service = new CustomerMessageService(whatsApp, email, sms);

        var customer = new Customer { OwnerUserId = 42, WhatsAppNumber = "9988776655" };

        var result = await service.SendAsync(customer, "", "ignored", "Hello WA");

        Assert.True(result.Success);
        Assert.Equal("wa-1", result.ProviderMessageId);
        Assert.Equal(1, whatsApp.SendCalls);
        Assert.Equal(42, whatsApp.LastOwnerUserId);
        Assert.Equal("9988776655", whatsApp.LastTo);
        Assert.Equal("Hello WA", whatsApp.LastMessage);
    }

    private sealed class FakeWhatsAppSender : IWhatsAppSender
    {
        public int SendCalls { get; private set; }
        public long LastOwnerUserId { get; private set; }
        public string LastTo { get; private set; } = string.Empty;
        public string LastMessage { get; private set; } = string.Empty;

        public Task<NotificationResult> SendAsync(long ownerUserId, string to, string message, CancellationToken cancellationToken = default)
        {
            SendCalls++;
            LastOwnerUserId = ownerUserId;
            LastTo = to;
            LastMessage = message;
            return Task.FromResult(NotificationResult.Ok("wa-1"));
        }

        public Task<NotificationResult> SendTemplateAsync(long ownerUserId, string to, string templateName, string languageCode, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public int SendCalls { get; private set; }
        public string LastTo { get; private set; } = string.Empty;
        public string LastSubject { get; private set; } = string.Empty;

        public Task<NotificationResult> SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            SendCalls++;
            LastTo = to;
            LastSubject = subject;
            return Task.FromResult(NotificationResult.Ok("email-1"));
        }
    }

    private sealed class FakeSmsSender : ISmsSender
    {
        public int SendCalls { get; private set; }
        public string LastTo { get; private set; } = string.Empty;
        public string LastMessage { get; private set; } = string.Empty;

        public Task<NotificationResult> SendAsync(string to, string message, CancellationToken cancellationToken = default)
        {
            SendCalls++;
            LastTo = to;
            LastMessage = message;
            return Task.FromResult(NotificationResult.Ok("sms-1"));
        }
    }
}
