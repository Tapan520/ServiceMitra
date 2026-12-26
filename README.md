# ServiceMitra

`ServiceMitra` is a `.NET 9` Razor Pages + Minimal API application for service businesses (salon, car, bike, AC, RO, etc.) to:

- manage customers
- create service invoices
- schedule automated reminders
- send bills/greetings via WhatsApp, Email, and SMS (SMS currently stub)
- track service order stages
- export order timeline PDF

## Tech Stack

- `.NET 9` (`Microsoft.NET.Sdk.Web`)
- Razor Pages + Minimal APIs
- `MySqlConnector`
- `QuestPDF`

## Project Structure

- `Program.cs` - DI, HTTP pipeline, minimal API routes
- `Data/` - MySQL options, connection factory, DB initializer
- `Repositories/` - data access layer
- `Models/` - domain and DTO models
- `Notifications/` - WhatsApp/Email/SMS senders and message service
- `Reminders/` - reminder dispatch + background worker
- `Pages/` - Razor Pages UI (Customers, Invoices, Orders, Greetings)
- `Mobile/` - request/response DTOs for mobile APIs
- `Services/` - PDF export services
- `docs/` - detailed technical docs

## Features Implemented

- Customers CRUD (add/edit/list)
- Invoices + next-service reminder scheduling
- Reminder worker processing pending reminders
- Channel support:
  - WhatsApp Cloud API (`UseConsoleStub` toggle)
  - SMTP Email
  - SMS console stub
- Service Orders with stage workflow (1..7)
- Order stage history
- PDF export for order timeline
- Mobile endpoints for customers/invoices/orders/greetings
- WhatsApp webhook verify + payload receive endpoint

## Template messages and occasions

1. Get each template approved in Meta WhatsApp Manager (body variables only; header and button variables are not supported).
2. Admin/SuperAdmin: **WhatsApp Templates** - enter the same name, language and body, then mark it Approved. Four Draft samples are created on first run.
3. Shop owner: **Message Setup** - pick templates for service reminders, birthdays, anniversaries and festivals.
4. Customers: add date of birth / anniversary. A customer who replies STOP is opted out of WhatsApp messages.

Occasion times use `Messaging:TimeZone` (default `Asia/Kolkata`). Greetings, Campaigns and bill messages still send free text, which Meta delivers only within 24 hours of the customer's last message.

## Prerequisites

- .NET SDK 9+
- MySQL 8+

## Configuration

Copy `appsettings.example.json` to `appsettings.json` and set values.

Required settings:

- `MySql:ConnectionString`
- `WhatsAppCloud:*` (if not using stub)
- `Email:*` (for SMTP sending)

## Run Locally

1. Restore/build:

```powershell
dotnet restore
dotnet build
```

2. Run:

```powershell
dotnet run --project ServiceMitra.csproj
```

3. Open app URL shown in console.

> On startup, `DatabaseInitializer` creates required tables and inserts sample seed rows when empty.

## Key UI Pages

- `/Customers/Index`
- `/Invoices/Index`
- `/Orders/Index`
- `/Greetings/Index`

## Key API Endpoints

### Mobile APIs

- `GET /api/mobile/customers`
- `POST /api/mobile/customers`
- `GET /api/mobile/invoices`
- `POST /api/mobile/invoices`
- `GET /api/mobile/orders`
- `POST /api/mobile/orders`
- `PATCH /api/mobile/orders/{orderId}/stage`
- `POST /api/mobile/greetings/send`

### Webhooks

- `GET /api/webhooks/whatsapp` (Meta verification)
- `POST /api/webhooks/whatsapp`

## Notes

- Current auth/authorization is not implemented yet.
- Sensitive credentials should be moved to user secrets or environment variables for production.
