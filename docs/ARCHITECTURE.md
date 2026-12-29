# Architecture Overview

## High-level

- Razor Pages for internal operator workflows.
- Minimal APIs for mobile/app integrations.
- Repository-based MySQL data access.
- Background worker for scheduled reminders.
- Notification abstraction for channel-based sending.

## Data Layer

`DatabaseInitializer` creates the schema, draft sample templates and the Super Admin account.

Primary tables:

- `customers`
- `service_invoices`
- `reminder_schedules`
- `outbound_messages`
- `service_orders`
- `service_order_stage_history`

## Reminder Lifecycle

1. Invoice created with `next_service_date` and channel.
2. Record inserted in `reminder_schedules` as `pending`.
3. `ReminderWorker` polls due records.
4. `ReminderDispatcher` sends via selected channel.
5. `ReminderRepository` marks `sent`/`failed` and logs `outbound_messages`.

## Messaging Channels

- WhatsApp: `WhatsAppCloudSender`
- Email: `SmtpEmailSender`
- SMS: `TwilioSmsSender` (test mode by default)

`CustomerMessageService` routes generic message requests to channel sender.

## Order Tracking Domain

Order stages are fixed in `OrderStageCatalog`:

1. Order Received
2. Inspection
3. Quotation Shared
4. Work In Progress
5. Service Completed
6. Billing & Payment
7. Next Service Scheduled

Order stage transitions are tracked in `service_order_stage_history`.

## PDF Export

`OrderTimelinePdfExporter` uses `QuestPDF` to generate timeline reports for individual orders.

## Startup/DI

All service registrations and API routes are in `Program.cs`.

This file is the first source to inspect before adding features.
