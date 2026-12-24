# Contributing

Thanks for contributing to `ServiceMitra`.

## Project Type

- `.NET 9` Razor Pages + Minimal APIs
- MySQL data store

## Setup

1. Install prerequisites:
   - .NET SDK 9+
   - MySQL 8+
2. Copy `appsettings.example.json` to `appsettings.json`.
3. Configure required settings:
   - `MySql:ConnectionString`
4. Optional channel config:
   - `WhatsAppCloud:*`
   - `Email:*`

## Build and Run

```powershell
dotnet restore
dotnet build
dotnet run --project ServiceMitra.csproj
```

If startup fails with MySQL access denied, fix DB credentials/grants first.

## Coding Guidelines

- Keep changes minimal and scoped.
- Follow existing naming and folder conventions.
- Prefer repository/service abstractions already present.
- Do not hardcode secrets.
- Add/update docs when API or behavior changes.

## Pull Request Checklist

- [ ] Build passes locally (`dotnet build`)
- [ ] New endpoints/pages tested manually
- [ ] Config changes reflected in docs
- [ ] `README.md` and `docs/*` updated where relevant
- [ ] `CHANGELOG.md` updated

## Suggested Commit Style

Use clear, scoped messages, for example:

- `feat(reminders): add email dispatch support`
- `feat(api): add mobile greetings endpoint`
- `docs: update setup and api references`
