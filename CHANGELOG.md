# Changelog

All notable changes to `ServiceMitra` are documented in this file.

## [0.2.0] - 2026-01-15

### Added
- Phase-2 notification capabilities:
  - WhatsApp Cloud API sender (`Notifications/WhatsAppCloudSender`)
  - SMTP email sender (`Notifications/SmtpEmailSender`)
- Reminder dispatch support for `whatsapp` and `email` channels.
- WhatsApp webhook endpoints:
  - `GET /api/webhooks/whatsapp` (verification)
  - `POST /api/webhooks/whatsapp` (event intake)
- Mobile API endpoints:
  - `GET/POST /api/mobile/customers`
  - `GET/POST /api/mobile/invoices`
  - `POST /api/mobile/greetings/send`
- App configuration sections in `appsettings.json`:
  - `WhatsAppCloud`
  - `Email`

### Changed
- `Program.cs` DI and endpoint wiring expanded for channel senders and mobile APIs.
- Invoice Razor Page channel selection now supports Email.

### Notes
- Build verified successfully.
- Local run requires valid MySQL credentials in `MySql:ConnectionString`.

## [0.1.0] - 2026-01-15

### Added
- Phase-1 platform foundation:
  - MySQL connectivity (`MySqlConnector`)
  - Startup schema initialization (`Data/DatabaseInitializer`)
  - Core tables:
    - `customers`
    - `service_invoices`
    - `reminder_schedules`
    - `outbound_messages`
  - Repositories for customers, invoices, and reminders
  - Background reminder processor (`Reminders/ReminderWorker`)
  - Reminder dispatcher + WhatsApp stub sender
- Razor Pages:
  - `Pages/Customers/Index` and `Pages/Customers/Edit`
  - `Pages/Invoices/Index`
- Navigation and dashboard updates.

### Notes
- Build verified successfully.
- Initial local run failed until DB credentials are correctly configured.
