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
- `Pages/` - Razor Pages UI (Customers, Bills, Send, Auto Messages, Admin, Orders)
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

## WhatsApp per shop, templates and occasions

Each shop owner sends from their own WhatsApp Cloud API account and uses their own templates.

1. Admin: create the shop owner and assign the shop (Shops page). An Admin can manage only shops assigned to them.
2. Admin: **Shop WhatsApp** - enter the Phone number ID, Business Account ID and a permanent token. They are checked with Meta before saving.
3. Admin: **WhatsApp Templates** - choose the shop, pick a template from its Meta account, set the occasion and variables, save.
4. Shop owner: **Auto Messages** - select templates for service reminders, bills, birthdays, anniversaries and festivals. **Send Messages** - send or schedule offers and greetings to all customers, one interest, or selected customers.
5. Meta app of the shop: webhook `/api/webhooks/whatsapp`, verify token from Admin Settings, subscribe to `messages`. Enter the app secret on Shop WhatsApp if it is not the platform's app.

Tokens are encrypted with keys in `DataProtection:KeysPath` (default `App_Data/keys`). Keep that folder private, back it up and share it between servers; without it tokens must be entered again.

**AOC Portal:** a shop can send through AOC Portal instead of Meta. In Shop WhatsApp choose AOC Portal and enter the From number and API key, then add its approved templates by hand in Templates. Set the webhook address shown there in AOC for delivery reports and STOP replies. The send address can be changed with `AocPortal:BaseUrl`.

Customers without a shop owner use the platform account in Admin Settings. Customers who reply STOP are opted out. Occasion times use `Messaging:TimeZone`. The mobile greeting API still sends free text, which Meta delivers only within 24 hours of the customer's last message.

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

> On startup, `DatabaseInitializer` creates required tables, draft sample templates and the Super Admin account.

## Key UI Pages

- `/Customers/Index`
- `/Invoices/Index`
- `/Orders/Index`
- `/Send`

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
