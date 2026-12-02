# Progress

| Stage | Topic | Status |
|---|---|---|
| 0 | Tool and version check | ✅ Done |
| 1 | Architecture and database design | ✅ Done (awaiting review) |
| 2 | Backend skeleton, database, migrations | ⏳ Next |
| 3 | Authentication and roles | |
| 4 | Services, staff, working hours | |
| 5 | Appointment logic, double-booking prevention, concurrency test | |
| 6 | React frontend | |
| 7 | Docker Compose, GitHub Actions, README | |
| 8 | WhatsApp notification (interface + mock sender) | |

## Stage 0: Tool and version check

Verified versions on the development machine:

| Tool | Version |
|---|---|
| git | 2.40.1 |
| .NET SDK | 10.0.401 (ASP.NET Core runtime 10.0.12) |
| Node.js / npm | 26.14.0 / 11.21.3 (via nvm) |
| dotnet-ef | 10.0.15 (global and local manifest) |
| SQL Server | 2022 Developer (16.0.1220.3), default instance `.` |
| Docker | not installed. Docker is validated in GitHub Actions |

## Stage 1: Architecture and database design

- Added [architecture.md](architecture.md), [database.md](database.md), [api.md](api.md), [decisions.md](decisions.md).
- `.gitignore`: ignore `.env` and `.env.*` (except `.env.example`) and `dist/`.
- Added `.nvmrc` and `dotnet-tools.json` (local tool manifest with dotnet-ef).
- No application code yet.
