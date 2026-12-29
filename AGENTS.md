# AGENTS Guide (AI Tooling Context)

This file provides fast context for AI assistants/tools working in this repository.

## Primary Goal

Build and maintain a service-industry communication platform:

- customer management
- invoice + reminder scheduling
- greetings/bill messaging
- order stage tracking
- mobile API support

## Tech/Architecture

- Framework: `.NET 9` ASP.NET Core
- UI: Razor Pages (primary)
- API: Minimal APIs in `Program.cs`
- DB: MySQL via `MySqlConnector`
- Background job: `ReminderWorker` (`BackgroundService`)
- PDF: `QuestPDF`

## Coding Conventions

- Keep changes minimal and focused.
- Prefer existing abstractions (`Repository`, `Notification` interfaces).
- Do not introduce EF Core unless explicitly requested.
- Respect nullable reference types.
- Keep Razor Pages preference over MVC/Blazor.

## Important Runtime Flow

1. App starts.
2. `DatabaseInitializer.InitializeAsync()` runs.
3. Schema is auto-created if missing.
4. `ReminderWorker` polls due reminders and dispatches messages.

## Core Components

### Data

- `Data/MySqlOptions.cs`
- `Data/MySqlConnectionFactory.cs`
- `Data/DatabaseInitializer.cs`

### Repositories

- Customers: `ICustomerRepository`, `CustomerRepository`
- Invoices: `IInvoiceRepository`, `InvoiceRepository`
- Reminders: `IReminderRepository`, `ReminderRepository`
- Orders: `IOrderRepository`, `OrderRepository`

### Notifications

- `IWhatsAppSender` -> `WhatsAppCloudSender`
- `IEmailSender` -> `SmtpEmailSender`
- `ISmsSender` -> `TwilioSmsSender` (test mode by default)
- `ICustomerMessageService` -> channel router

### Reminder System

- `Reminders/ReminderWorker.cs`
- `Reminders/ReminderDispatcher.cs`

## APIs to Preserve

Defined in `Program.cs` under:

- `/api/mobile/*`
- `/api/webhooks/whatsapp`

If adding endpoints, keep naming and payload style consistent with existing DTOs in `Mobile/MobileDtos.cs`.

## Configuration Keys

From `appsettings.json`:

- `MySql:ConnectionString`
- `WhatsAppCloud:*`
- `Email:*`
- `Sms:*`

## Known Constraints

- No authentication/authorization layer implemented yet.
- Webhook POST currently logs payload but does not persist delivery status.
- SMS is stub only in current phase.

## Safe Change Strategy for AI

1. Read `Program.cs` first for registration/routes.
2. Inspect relevant repository/service before editing.
3. Keep DB schema changes in `DatabaseInitializer.cs`.
4. Build after changes.
5. Do not expose secrets in committed files.
