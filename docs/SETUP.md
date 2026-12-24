# Setup Guide

## 1) Prerequisites

- .NET SDK 9+
- MySQL 8+

## 2) Configure app settings

Use `appsettings.example.json` as template.

Set at minimum:

- `MySql.ConnectionString`

Optional but recommended:

- `WhatsAppCloud` credentials
- `Email` SMTP credentials

## 3) Build

```powershell
dotnet restore
dotnet build
```

## 4) Run

```powershell
dotnet run --project ServiceMitra.csproj
```

On startup, DB tables are created automatically if missing.

## 5) Verify

- Open home page
- Navigate to:
  - `/Customers/Index`
  - `/Invoices/Index`
  - `/Orders/Index`
  - `/Greetings/Index`

## Common Issue

### MySQL access denied

If startup fails with `Access denied for user ...`:

- verify username/password in connection string
- verify user grants in MySQL
- verify host/port
