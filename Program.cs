using ServiceMitra.Data;
using ServiceMitra.Messaging;
using ServiceMitra.Notifications;
using ServiceMitra.Reminders;
using ServiceMitra.Repositories;
using ServiceMitra.Mobile;
using Microsoft.Extensions.Options;
using ServiceMitra.Models;
using ServiceMitra.Services;
using QuestPDF.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using ServiceMitra.Security;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = LicenseType.Community;

// Add services to the container.
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Account/Login");
    options.Conventions.AllowAnonymousToPage("/Account/Register");
    options.Conventions.AllowAnonymousToPage("/Account/AccessDenied");
    options.Conventions.AllowAnonymousToPage("/Error");
    options.Conventions.AllowAnonymousToPage("/Privacy");

    options.Conventions.AuthorizeFolder("/Customers", "OperatorAccess");
    options.Conventions.AuthorizeFolder("/Invoices", "OperatorAccess");
    options.Conventions.AuthorizeFolder("/Orders", "AdminOrSuperAdmin");
    options.Conventions.AuthorizeFolder("/Send", "ShopMessaging");
    options.Conventions.AuthorizeFolder("/Admin", "AdminOrSuperAdmin");
    options.Conventions.AuthorizeFolder("/Messaging", "ShopMessaging");
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);

        // Logins can last weeks, so sign out accounts that were disabled or changed role since.
        options.Events.OnValidatePrincipal = async context =>
        {
            var email = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
            var users = context.HttpContext.RequestServices.GetRequiredService<IUserAuthRepository>();
            var user = string.IsNullOrWhiteSpace(email)
                ? null
                : await users.GetByEmailAsync(email, context.HttpContext.RequestAborted);

            if (user is null
                || !user.IsActive
                || !string.Equals(user.ApprovalStatus, UserApprovalStatuses.Approved, StringComparison.OrdinalIgnoreCase)
                || context.Principal?.IsInRole(user.RoleName) != true
                || context.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value != user.Id.ToString()
                || context.Principal.FindFirst(PasswordStamp.ClaimType)?.Value != PasswordStamp.From(user.PasswordHash))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOrSuperAdmin", policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.SuperAdmin));

    options.AddPolicy("OperatorAccess", policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.SuperAdmin, AppRoles.ShopOwner, AppRoles.Customer));

    options.AddPolicy("ShopMessaging", policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.SuperAdmin, AppRoles.ShopOwner));

    options.AddPolicy("SuperAdminOnly", policy =>
        policy.RequireRole(AppRoles.SuperAdmin));
});

builder.Services.Configure<MySqlOptions>(builder.Configuration.GetSection("MySql"));
builder.Services.Configure<WhatsAppCloudOptions>(builder.Configuration.GetSection("WhatsAppCloud"));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<SmsOptions>(builder.Configuration.GetSection("Sms"));
builder.Services.Configure<SuperAdminSeedOptions>(builder.Configuration.GetSection("SuperAdminSeed"));
builder.Services.AddSingleton<IMySqlConnectionFactory, MySqlConnectionFactory>();
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<IInvoiceRepository, InvoiceRepository>();
builder.Services.AddScoped<IUserAuthRepository, UserAuthRepository>();
builder.Services.AddScoped<IAdminPanelRepository, AdminPanelRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderTimelinePdfExporter, OrderTimelinePdfExporter>();
builder.Services.AddScoped<IReminderRepository, ReminderRepository>();
builder.Services.AddScoped<IScheduledMessageRepository, ScheduledMessageRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.Configure<MessagingOptions>(builder.Configuration.GetSection("Messaging"));
builder.Services.AddScoped<IMessagingRepository, MessagingRepository>();
builder.Services.AddScoped<IShopWhatsAppRepository, ShopWhatsAppRepository>();
builder.Services.AddHttpClient<IMetaWhatsAppClient, MetaWhatsAppClient>(client => client.Timeout = TimeSpan.FromSeconds(20));

// Keys that encrypt shop tokens must survive restarts and redeployments.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
keysPath = string.IsNullOrWhiteSpace(keysPath) ? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys") : keysPath;
builder.Services.AddDataProtection()
    .SetApplicationName("ServiceMitra")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
builder.Services.AddScoped<IMessageControlRepository, MessageControlRepository>();
builder.Services.AddScoped<IMessageGate, MessageGate>();
builder.Services.AddScoped<IMessageResender, MessageResender>();
builder.Services.AddScoped<ITemplateMessenger, TemplateMessenger>();
builder.Services.AddScoped<IBillSender, BillSender>();
builder.Services.AddScoped<IReminderDispatcher, ReminderDispatcher>();
builder.Services.AddHttpClient<IWhatsAppSender, WhatsAppCloudSender>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddHttpClient<ISmsSender, TwilioSmsSender>();
builder.Services.AddScoped<ICustomerMessageService, CustomerMessageService>();
builder.Services.AddHostedService<ReminderWorker>();
builder.Services.AddHostedService<ScheduledMessageWorker>();
builder.Services.AddHostedService<OccasionWorker>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
    var mySqlOptions = scope.ServiceProvider.GetRequiredService<IOptions<MySqlOptions>>().Value;
    try
    {
        await initializer.InitializeAsync();
    }
    catch (Exception ex)
    {
        if (mySqlOptions.SkipInitializationOnStartupFailure)
        {
            logger.LogWarning(ex, "Database initialization failed. App will continue to run, but DB-backed features may fail until connection is fixed.");
        }
        else
        {
            throw;
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/mobile/customers", async (System.Security.Claims.ClaimsPrincipal user, ICustomerRepository repository, CancellationToken cancellationToken) =>
{
    var ownerUserId = GetOwnerScopeUserId(user);
    var customers = await repository.GetAllAsync(ownerUserId, cancellationToken);
    var response = customers.Select(x => new MobileCustomerDto
    {
        Id = x.Id,
        FullName = x.FullName,
        PhoneNumber = x.PhoneNumber,
        WhatsAppNumber = x.WhatsAppNumber,
        Email = x.Email,
        ServiceType = x.ServiceType,
        Interests = x.Interests,
        DateOfBirth = x.DateOfBirth,
        AnniversaryDate = x.AnniversaryDate
    });

    return Results.Ok(response);
}).RequireAuthorization("OperatorAccess");

app.MapPost("/api/mobile/customers", async (System.Security.Claims.ClaimsPrincipal user, CreateMobileCustomerRequest request, ICustomerRepository repository, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.FullName))
    {
        return Results.BadRequest(new { error = "fullName is required." });
    }

    var customer = new ServiceMitra.Models.Customer
    {
        FullName = request.FullName.Trim(),
        PhoneNumber = Normalize(request.PhoneNumber),
        WhatsAppNumber = Normalize(request.WhatsAppNumber),
        Email = Normalize(request.Email),
        ServiceType = Normalize(request.ServiceType),
        Interests = Normalize(request.Interests),
        DateOfBirth = request.DateOfBirth,
        AnniversaryDate = request.AnniversaryDate
    };

    var ownerUserId = GetOwnerScopeUserId(user);
    var id = await repository.CreateAsync(customer, ownerUserId, cancellationToken);
    return Results.Created($"/api/mobile/customers/{id}", new { id });
}).RequireAuthorization("OperatorAccess");

app.MapGet("/api/mobile/invoices", async (System.Security.Claims.ClaimsPrincipal user, IInvoiceRepository repository, CancellationToken cancellationToken) =>
{
    var ownerUserId = GetOwnerScopeUserId(user);
    var invoices = await repository.GetRecentAsync(200, ownerUserId, cancellationToken);
    var response = invoices.Select(x => new MobileInvoiceDto
    {
        Id = x.Id,
        CustomerId = x.CustomerId,
        CustomerName = x.CustomerName,
        BillNumber = x.BillNumber,
        Amount = x.Amount,
        ServiceDate = x.ServiceDate,
        NextServiceDate = x.NextServiceDate,
        Notes = x.Notes
    });

    return Results.Ok(response);
}).RequireAuthorization("OperatorAccess");

app.MapPost("/api/mobile/invoices", async (
    System.Security.Claims.ClaimsPrincipal user,
    CreateMobileInvoiceRequest request,
    IInvoiceRepository repository,
    ICustomerRepository customerRepository,
    IBillSender billSender,
    CancellationToken cancellationToken) =>
{
    if (request.CustomerId <= 0)
    {
        return Results.BadRequest(new { error = "customerId must be greater than zero." });
    }

    var resolvedAmount = BillAmountCalculator.ResolveAmount(request.Amount, request.Notes);

    if (resolvedAmount <= 0)
    {
        return Results.BadRequest(new { error = "amount must be greater than zero, or include item amounts in notes." });
    }

    if (request.NextServiceDate.HasValue && request.NextServiceDate.Value.Date < request.ServiceDate.Date)
    {
        return Results.BadRequest(new { error = "nextServiceDate cannot be before serviceDate." });
    }

    if (request.ReminderDaysBefore < 0)
    {
        return Results.BadRequest(new { error = "reminderDaysBefore cannot be negative." });
    }

    var reminderChannel = string.IsNullOrWhiteSpace(request.ReminderChannel) ? "whatsapp" : request.ReminderChannel.Trim().ToLowerInvariant();

    if (reminderChannel is not ("whatsapp" or "email" or "sms"))
    {
        return Results.BadRequest(new { error = "reminderChannel must be 'whatsapp', 'email' or 'sms'." });
    }

    var ownerUserId = GetOwnerScopeUserId(user);

    long invoiceId;
    try
    {
        invoiceId = await repository.CreateAsync(
            request.CustomerId,
            Normalize(request.BillNumber),
            resolvedAmount,
            request.ServiceDate,
            request.NextServiceDate,
            Normalize(request.Notes),
            request.ReminderDaysBefore,
            reminderChannel,
            ownerUserId,
            cancellationToken);
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }

    if (request.SendBillNow)
    {
        var billChannel = string.IsNullOrWhiteSpace(request.BillChannel)
            ? reminderChannel
            : request.BillChannel.Trim().ToLowerInvariant();

        if (billChannel is not ("whatsapp" or "email" or "sms"))
        {
            return Results.BadRequest(new { error = "billChannel must be 'whatsapp', 'email' or 'sms'." });
        }

        var customer = await customerRepository.GetByIdAsync(request.CustomerId, ownerUserId, cancellationToken);
        if (customer is not null)
        {
            await billSender.SendAsync(customer, billChannel, request.BillNumber, request.Amount, request.ServiceDate, request.BillMessage, request.Notes, cancellationToken);
        }
    }

    return Results.Created($"/api/mobile/invoices/{invoiceId}", new { id = invoiceId });
}).RequireAuthorization("OperatorAccess");

app.MapGet("/api/mobile/orders", async (IOrderRepository repository, CancellationToken cancellationToken) =>
{
    var orders = await repository.GetRecentAsync(200, cancellationToken);
    var response = orders.Select(x => new MobileOrderDto
    {
        Id = x.Id,
        CustomerId = x.CustomerId,
        CustomerName = x.CustomerName,
        OrderNumber = x.OrderNumber,
        ServiceTitle = x.ServiceTitle,
        AssetType = x.AssetType,
        AssetIdentifier = x.AssetIdentifier,
        CurrentStageNo = x.CurrentStageNo,
        CurrentStageName = x.CurrentStageName,
        ScheduledDate = x.ScheduledDate,
        Notes = x.Notes,
        CreatedUtc = x.CreatedUtc
    });

    return Results.Ok(response);
}).RequireAuthorization("AdminOrSuperAdmin");

app.MapPost("/api/mobile/orders", async (CreateMobileOrderRequest request, IOrderRepository repository, CancellationToken cancellationToken) =>
{
    if (request.CustomerId <= 0)
    {
        return Results.BadRequest(new { error = "customerId must be greater than zero." });
    }

    if (string.IsNullOrWhiteSpace(request.ServiceTitle))
    {
        return Results.BadRequest(new { error = "serviceTitle is required." });
    }

    var id = await repository.CreateAsync(
        request.CustomerId,
        Normalize(request.OrderNumber),
        request.ServiceTitle,
        Normalize(request.AssetType),
        Normalize(request.AssetIdentifier),
        request.ScheduledDate,
        Normalize(request.Notes),
        cancellationToken);

    return Results.Created($"/api/mobile/orders/{id}", new { id });
}).RequireAuthorization("AdminOrSuperAdmin");

app.MapPatch("/api/mobile/orders/{orderId:long}/stage", async (
    long orderId,
    UpdateMobileOrderStageRequest request,
    IOrderRepository repository,
    CancellationToken cancellationToken) =>
{
    if (orderId <= 0)
    {
        return Results.BadRequest(new { error = "orderId must be greater than zero." });
    }

    if (!OrderStageCatalog.IsValid(request.StageNo))
    {
        return Results.BadRequest(new { error = "stageNo must be between 1 and 7." });
    }

    await repository.UpdateStageAsync(orderId, request.StageNo, Normalize(request.Remarks), cancellationToken);
    return Results.Ok(new { success = true, orderId, stageNo = request.StageNo });
}).RequireAuthorization("AdminOrSuperAdmin");

app.MapPost("/api/mobile/greetings/send", async (
    System.Security.Claims.ClaimsPrincipal user,
    SendGreetingRequest request,
    ICustomerRepository customerRepository,
    ICustomerMessageService messageService,
    CancellationToken cancellationToken) =>
{
    if (request.CustomerId <= 0)
    {
        return Results.BadRequest(new { error = "customerId must be greater than zero." });
    }

    if (string.IsNullOrWhiteSpace(request.Message))
    {
        return Results.BadRequest(new { error = "message is required." });
    }

    var ownerUserId = GetOwnerScopeUserId(user);
    var customer = await customerRepository.GetByIdAsync(request.CustomerId, ownerUserId, cancellationToken);
    if (customer is null)
    {
        return Results.NotFound(new { error = "Customer not found." });
    }

    var channel = string.IsNullOrWhiteSpace(request.Channel) ? "whatsapp" : request.Channel.Trim().ToLowerInvariant();
    if (channel is not ("whatsapp" or "email" or "sms"))
    {
        return Results.BadRequest(new { error = "channel must be 'whatsapp', 'email' or 'sms'." });
    }

    var subject = string.IsNullOrWhiteSpace(request.Subject) ? "Greetings from Service Provider" : request.Subject.Trim();
    var result = await messageService.SendAsync(customer, channel, subject, request.Message.Trim(), promotional: true, cancellationToken);

    return result.Success
        ? Results.Ok(new { success = true, channel, providerMessageId = result.ProviderMessageId })
        : Results.BadRequest(new { success = false, channel, error = result.Error });
}).RequireAuthorization("OperatorAccess");

app.MapGet("/api/webhooks/whatsapp", async (HttpRequest request, IConfiguration configuration, IAdminPanelRepository adminPanelRepository, CancellationToken cancellationToken) =>
{
    var mode = request.Query["hub.mode"].ToString();
    var token = request.Query["hub.verify_token"].ToString();
    var challenge = request.Query["hub.challenge"].ToString();

    var dbSettings = await adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);
    var expectedToken = string.IsNullOrWhiteSpace(dbSettings.WhatsAppWebhookVerifyToken)
        ? configuration["WhatsAppCloud:WebhookVerifyToken"]
        : dbSettings.WhatsAppWebhookVerifyToken;

    if (mode == "subscribe" && !string.IsNullOrWhiteSpace(expectedToken) && token == expectedToken)
    {
        return Results.Text(challenge);
    }

    return Results.Unauthorized();
}).AllowAnonymous();

app.MapPost("/api/webhooks/whatsapp", async (
    HttpContext context,
    ILoggerFactory loggerFactory,
    IReminderRepository reminderRepository,
    ICustomerRepository customerRepository,
    IAdminPanelRepository adminPanelRepository,
    IShopWhatsAppRepository shopAccounts,
    IConfiguration configuration,
    CancellationToken cancellationToken) =>
{
    var logger = loggerFactory.CreateLogger("WhatsAppWebhook");

    using var payloadStream = new MemoryStream();
    await context.Request.Body.CopyToAsync(payloadStream, cancellationToken);
    var payloadBytes = payloadStream.ToArray();
    var payload = System.Text.Encoding.UTF8.GetString(payloadBytes);

    var dbSettings = await adminPanelRepository.GetIntegrationSettingsAsync(cancellationToken);
    var platformSecret = string.IsNullOrWhiteSpace(dbSettings.WhatsAppAppSecret)
        ? configuration["WhatsAppCloud:AppSecret"]
        : dbSettings.WhatsAppAppSecret;

    // The receiving number says which shop each change belongs to, and which app secret signed it.
    var changes = SplitWhatsAppChanges(payload);
    var owners = new Dictionary<string, long>(StringComparer.Ordinal);
    var secrets = new HashSet<string?>();
    foreach (var phoneNumberId in changes.Select(x => x.PhoneNumberId).DefaultIfEmpty(string.Empty).Distinct())
    {
        var account = phoneNumberId.Length == 0 ? null : await shopAccounts.GetByPhoneNumberIdAsync(phoneNumberId, cancellationToken);
        owners[phoneNumberId] = account?.OwnerUserId ?? 0;
        secrets.Add(string.IsNullOrWhiteSpace(account?.AppSecret) ? platformSecret : account.AppSecret);
    }

    // One signature covers the whole payload, so every number in it must share that secret.
    var appSecret = secrets.Count == 1 ? secrets.Single() : null;
    if (string.IsNullOrWhiteSpace(appSecret) || !IsWhatsAppSignatureValid(context.Request, payloadBytes, appSecret))
    {
        logger.LogWarning("WhatsApp webhook request rejected: missing app secret or invalid signature.");
        return Results.Unauthorized();
    }

    logger.LogInformation("WhatsApp webhook payload: {Payload}", payload);

    var processed = 0;
    var matched = 0;
    var inboundReceived = 0;
    var inboundSaved = 0;

    foreach (var (phoneNumberId, changePayload) in changes)
    {
        var owner = owners[phoneNumberId];

        foreach (var update in ParseWhatsAppStatusUpdates(changePayload))
        {
            processed++;
            if (await reminderRepository.UpdateOutboundStatusByProviderMessageIdAsync(
                    owner, update.ProviderMessageId, update.Status, update.Error, update.StatusUtc, context.RequestAborted))
            {
                matched++;
            }
        }

        var inboundMessages = ParseWhatsAppInboundMessages(changePayload);
        inboundReceived += inboundMessages.Count;
        inboundSaved += await reminderRepository.SaveInboundWhatsAppMessagesAsync(owner, inboundMessages, changePayload, cancellationToken);

        foreach (var inbound in inboundMessages)
        {
            var text = inbound.MessageText?.Trim().ToUpperInvariant();
            if (text is "STOP" or "UNSUBSCRIBE" && !string.IsNullOrWhiteSpace(inbound.FromNumber))
            {
                await customerRepository.OptOutWhatsAppAsync(owner, inbound.FromNumber, cancellationToken);
            }
        }
    }

    return Results.Ok(new { received = true, processed, matched, inboundReceived, inboundSaved });
}).AllowAnonymous();

// AOC does not sign its calls, so the shop's secret key in the address is what proves the sender.
app.MapPost("/api/webhooks/aoc/{key}", async (
    string key,
    HttpRequest request,
    IShopWhatsAppRepository shopAccounts,
    IReminderRepository reminderRepository,
    ICustomerRepository customerRepository,
    CancellationToken cancellationToken) =>
{
    var account = key.Length == 32 ? await shopAccounts.GetByWebhookKeyAsync(key, cancellationToken) : null;
    if (account is not { IsAoc: true })
    {
        return Results.Unauthorized();
    }

    using var reader = new StreamReader(request.Body);
    var payload = await reader.ReadToEndAsync(cancellationToken);
    if (AocWebhook.Parse(payload, account.PhoneNumberId) is not { } call)
    {
        return Results.Ok(new { received = false });
    }

    var matched = false;
    if (call.Status is { } update)
    {
        // The id is sent as "<uuid>:1"; accept a report with or without the ending.
        var bare = update.ProviderMessageId.Split(':')[0];
        foreach (var id in new[] { update.ProviderMessageId, bare, bare + ":1" }.Distinct())
        {
            if (await reminderRepository.UpdateOutboundStatusByProviderMessageIdAsync(account.OwnerUserId, id, update.Status, update.Error, update.StatusUtc, cancellationToken))
            {
                matched = true;
                break;
            }
        }
    }

    if (call.Inbound is { } inbound)
    {
        await reminderRepository.SaveInboundWhatsAppMessagesAsync(account.OwnerUserId, [inbound], payload, cancellationToken);
        if (inbound.MessageText?.Trim().ToUpperInvariant() is "STOP" or "UNSUBSCRIBE" && !string.IsNullOrWhiteSpace(inbound.FromNumber))
        {
            await customerRepository.OptOutWhatsAppAsync(account.OwnerUserId, inbound.FromNumber, cancellationToken);
        }
    }

    return Results.Ok(new { received = true, matched });
}).AllowAnonymous();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();

static string? Normalize(string? value)
{
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

static long? GetOwnerScopeUserId(System.Security.Claims.ClaimsPrincipal user)
{
    if (!IsOwnerScopedUser(user))
    {
        return null;
    }

    var rawUserId = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    return long.TryParse(rawUserId, out var userId) ? userId : null;
}

static bool IsOwnerScopedUser(System.Security.Claims.ClaimsPrincipal user)
{
    return user.IsInRole(AppRoles.ShopOwner) || user.IsInRole(AppRoles.Customer);
}

// One entry per change, each re-wrapped as a payload of its own.
static IReadOnlyList<(string PhoneNumberId, string Payload)> SplitWhatsAppChanges(string payload)
{
    var result = new List<(string, string)>();
    try
    {
        using var doc = System.Text.Json.JsonDocument.Parse(payload);
        foreach (var entry in doc.RootElement.GetProperty("entry").EnumerateArray())
        {
            foreach (var change in entry.GetProperty("changes").EnumerateArray())
            {
                var phoneNumberId = change.TryGetProperty("value", out var value)
                    && value.TryGetProperty("metadata", out var metadata)
                    && metadata.TryGetProperty("phone_number_id", out var id)
                        ? id.GetString() ?? string.Empty
                        : string.Empty;
                result.Add((phoneNumberId, $"{{\"entry\":[{{\"changes\":[{change.GetRawText()}]}}]}}"));
            }
        }
    }
    catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
    {
    }

    return result;
}

static IReadOnlyList<WhatsAppStatusUpdate> ParseWhatsAppStatusUpdates(string payload)
{
    var updates = new List<WhatsAppStatusUpdate>();

    if (string.IsNullOrWhiteSpace(payload))
    {
        return updates;
    }

    try
    {
        using var doc = System.Text.Json.JsonDocument.Parse(payload);
        if (!doc.RootElement.TryGetProperty("entry", out var entries) || entries.ValueKind != System.Text.Json.JsonValueKind.Array)
        {
            return updates;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("changes", out var changes) || changes.ValueKind != System.Text.Json.JsonValueKind.Array)
            {
                continue;
            }

            foreach (var change in changes.EnumerateArray())
            {
                if (!change.TryGetProperty("value", out var value))
                {
                    continue;
                }

                if (!value.TryGetProperty("statuses", out var statuses) || statuses.ValueKind != System.Text.Json.JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var statusItem in statuses.EnumerateArray())
                {
                    var messageId = statusItem.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    var status = statusItem.TryGetProperty("status", out var statusEl) ? statusEl.GetString() : null;

                    if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(status))
                    {
                        continue;
                    }

                    DateTime? timestampUtc = null;
                    if (statusItem.TryGetProperty("timestamp", out var tsEl))
                    {
                        var rawTs = tsEl.GetString();
                        if (long.TryParse(rawTs, out var unixTs))
                        {
                            timestampUtc = DateTimeOffset.FromUnixTimeSeconds(unixTs).UtcDateTime;
                        }
                    }

                    string? error = null;
                    if (statusItem.TryGetProperty("errors", out var errorsEl) && errorsEl.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        var firstError = errorsEl.EnumerateArray().FirstOrDefault();
                        if (firstError.ValueKind == System.Text.Json.JsonValueKind.Object)
                        {
                            var title = firstError.TryGetProperty("title", out var titleEl) ? titleEl.GetString() : null;
                            var message = firstError.TryGetProperty("message", out var messageEl) ? messageEl.GetString() : null;
                            error = string.IsNullOrWhiteSpace(title)
                                ? message
                                : string.IsNullOrWhiteSpace(message)
                                    ? title
                                    : $"{title}: {message}";
                        }
                    }

                    updates.Add(new WhatsAppStatusUpdate(messageId, status, error, timestampUtc));
                }
            }
        }
    }
    catch
    {
    }

    return updates;
}

static IReadOnlyList<InboundWhatsAppMessage> ParseWhatsAppInboundMessages(string payload)
{
    var messages = new List<InboundWhatsAppMessage>();

    if (string.IsNullOrWhiteSpace(payload))
    {
        return messages;
    }

    try
    {
        using var doc = System.Text.Json.JsonDocument.Parse(payload);
        if (!doc.RootElement.TryGetProperty("entry", out var entries) || entries.ValueKind != System.Text.Json.JsonValueKind.Array)
        {
            return messages;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("changes", out var changes) || changes.ValueKind != System.Text.Json.JsonValueKind.Array)
            {
                continue;
            }

            foreach (var change in changes.EnumerateArray())
            {
                if (!change.TryGetProperty("value", out var value))
                {
                    continue;
                }

                var contactsByWaId = new Dictionary<string, string>(StringComparer.Ordinal);
                if (value.TryGetProperty("contacts", out var contactsEl) && contactsEl.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var contact in contactsEl.EnumerateArray())
                    {
                        var waId = contact.TryGetProperty("wa_id", out var waIdEl) ? waIdEl.GetString() : null;
                        string? profileName = null;

                        if (contact.TryGetProperty("profile", out var profileEl) &&
                            profileEl.ValueKind == System.Text.Json.JsonValueKind.Object &&
                            profileEl.TryGetProperty("name", out var nameEl))
                        {
                            profileName = nameEl.GetString();
                        }

                        if (!string.IsNullOrWhiteSpace(waId) && !string.IsNullOrWhiteSpace(profileName))
                        {
                            contactsByWaId[waId] = profileName;
                        }
                    }
                }

                if (!value.TryGetProperty("messages", out var messageItems) || messageItems.ValueKind != System.Text.Json.JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var messageItem in messageItems.EnumerateArray())
                {
                    var messageId = messageItem.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    var from = messageItem.TryGetProperty("from", out var fromEl) ? fromEl.GetString() : null;
                    var type = messageItem.TryGetProperty("type", out var typeEl) ? typeEl.GetString() : "text";

                    DateTime? messageUtc = null;
                    if (messageItem.TryGetProperty("timestamp", out var tsEl))
                    {
                        var rawTs = tsEl.GetString();
                        if (long.TryParse(rawTs, out var unixTs))
                        {
                            messageUtc = DateTimeOffset.FromUnixTimeSeconds(unixTs).UtcDateTime;
                        }
                    }

                    string? text = null;
                    if (messageItem.TryGetProperty("text", out var textEl) &&
                        textEl.ValueKind == System.Text.Json.JsonValueKind.Object &&
                        textEl.TryGetProperty("body", out var bodyEl))
                    {
                        text = bodyEl.GetString();
                    }

                    if (string.IsNullOrWhiteSpace(text))
                    {
                        text = $"[{type}] inbound message";
                    }

                    var profileName = (!string.IsNullOrWhiteSpace(from) && contactsByWaId.TryGetValue(from, out var mappedName))
                        ? mappedName
                        : null;

                    messages.Add(new InboundWhatsAppMessage
                    {
                        ProviderMessageId = messageId,
                        WaId = from,
                        FromNumber = from,
                        ProfileName = profileName,
                        MessageType = string.IsNullOrWhiteSpace(type) ? "text" : type,
                        MessageText = text,
                        MessageUtc = messageUtc
                    });
                }
            }
        }
    }
    catch
    {
    }

    return messages;
}

static bool IsWhatsAppSignatureValid(HttpRequest request, byte[] payloadBytes, string appSecret)
{
    if (!request.Headers.TryGetValue("X-Hub-Signature-256", out var signatureHeaderValues))
    {
        return false;
    }

    var signatureHeader = signatureHeaderValues.ToString();
    if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    var signatureHex = signatureHeader.Substring("sha256=".Length);
    if (signatureHex.Length != 64)
    {
        return false;
    }

    try
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(appSecret));
        var computedHash = hmac.ComputeHash(payloadBytes);

        var providedHash = Convert.FromHexString(signatureHex);
        if (providedHash.Length != 32)
        {
            return false;
        }

        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(computedHash, providedHash);
    }
    catch
    {
        return false;
    }
}

internal sealed record WhatsAppStatusUpdate(string ProviderMessageId, string Status, string? Error, DateTime? StatusUtc);
