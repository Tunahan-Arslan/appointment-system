# appointment-system

[![CI](https://github.com/Tunahan-Arslan/appointment-system/actions/workflows/ci.yml/badge.svg)](https://github.com/Tunahan-Arslan/appointment-system/actions/workflows/ci.yml)

**Türkçe özet:** Kuaför, güzellik salonu ve klinik gibi hizmet işletmeleri için bir online randevu sistemi.
Müşteriler internetten randevu alır, erteler veya iptal eder; personel kendi takvimini ve çalışma saatlerini,
yönetici ise hizmetleri, personeli ve tüm randevuları ayrı ekranlardan yönetir. Aynı anda gelen isteklerde
bile aynı saate iki randevu verilmez. Denemek için Docker Compose yeterlidir: bkz.
[Run with Docker](#run-with-docker).

An appointment booking system for service businesses such as beauty salons and clinics. Customers
book, reschedule and cancel appointments online. Staff see their own schedule and set their working
hours. Admins manage services, staff and every appointment.

Built with ASP.NET Core (.NET 10), Entity Framework Core, SQL Server and React + TypeScript. The UI is
in Turkish; code, comments and documentation are in English.

## Contents

- [Features](#features)
- [Screenshots](#screenshots)
- [Architecture](#architecture)
- [Preventing double bookings](#preventing-double-bookings)
- [Notifications (mock WhatsApp)](#notifications-mock-whatsapp)
- [Run with Docker](#run-with-docker)
- [Demo data (optional)](#demo-data-optional)
- [Local development](#local-development)
- [Tests and CI](#tests-and-ci)
- [Troubleshooting](#troubleshooting)
- [Documentation](#documentation)

## Features

| Role | What they can do |
|---|---|
| Visitor | Browse services, staff members and free time slots without an account |
| Customer | Register, book (service → staff member → day → time), see upcoming and past appointments, reschedule, cancel |
| Staff | See their own appointments grouped by day, cancel, edit their weekly working hours |
| Admin | Manage services and staff (create, edit, deactivate), assign services, set anyone's working hours, see and change every appointment |

- **No double bookings**, even with many requests at the same moment (see below).
- Free slots come from working hours, service duration, a 15-minute grid and existing appointments.
- All times are shown in the business time zone (`Europe/Istanbul` by default), whatever the visitor's
  computer is set to.
- JWT authentication with roles; endpoints require a login unless they are explicitly public.
- Login rate limit per client IP that also works correctly behind the reverse proxy.
- Clear error responses (RFC 9457 ProblemDetails), translated to Turkish in the UI.
- Optional demo data (services, staff, customers, appointments), so a fresh installation is not empty.
- Animated, mobile-friendly UI with keyboard support; all motion stops when the OS asks for reduced motion.
- Customer notifications when an appointment is booked, rescheduled or cancelled. **The WhatsApp sender is a
  mock: no message is ever sent, it is only written to the log** (see below).

## Screenshots

The interface is in Turkish. All names and contact details shown are made up.

### Customer

<table>
  <tr>
    <th width="50%">Booking</th>
    <th width="50%">Rescheduling (current time disabled)</th>
  </tr>
  <tr>
    <td valign="top"><img src="docs/screenshots/booking.png" alt="Booking page with service, staff member, day and free times"></td>
    <td valign="top"><img src="docs/screenshots/reschedule.png" alt="Reschedule page with the current time disabled"></td>
  </tr>
</table>

<table>
  <tr>
    <th width="50%">My appointments</th>
    <th width="50%">Slot taken by someone else (409)</th>
  </tr>
  <tr>
    <td valign="top"><img src="docs/screenshots/my-appointments.png" alt="Booking confirmation above upcoming and cancelled appointments"></td>
    <td valign="top"><img src="docs/screenshots/conflict.png" alt="Message shown when the chosen time was just taken"></td>
  </tr>
</table>

<p align="center">
  <img src="docs/screenshots/booking-mobile.png" alt="Booking page on a phone" width="280">
</p>

### Staff and admin

<table>
  <tr>
    <th width="50%">Staff schedule by day</th>
    <th width="50%">Working hours validation</th>
  </tr>
  <tr>
    <td valign="top"><img src="docs/screenshots/staff-schedule.png" alt="A staff member's appointments grouped by day"></td>
    <td valign="top"><img src="docs/screenshots/working-hours.png" alt="Working hours editor with an invalid row marked"></td>
  </tr>
</table>

<table>
  <tr>
    <th width="50%">Admin: staff details</th>
    <th width="50%">Swagger UI</th>
  </tr>
  <tr>
    <td valign="top"><img src="docs/screenshots/admin-staff.png" alt="Admin page with staff details, status and services"></td>
    <td valign="top"><img src="docs/screenshots/swagger.png" alt="Swagger UI listing the API endpoints"></td>
  </tr>
</table>

## Architecture

```
 Browser ──► web (nginx) ──/api/──► api (ASP.NET Core) ──► db (SQL Server)
             React build files       controllers, EF Core
             one origin, no CORS     JWT, rate limit, row locks
```

- **API** (`src/AppointmentSystem.Api`): one ASP.NET Core project organised by feature
  (`Features/Auth`, `Services`, `Staff`, `Availability`, `Appointments`). Controllers talk to EF Core
  directly through small service classes; there is no repository layer.
- **Database**: SQL Server, schema from EF Core migrations. Appointments are stored as UTC instants;
  working hours as local times of the business. Rules are also enforced with check constraints and indexes.
- **Web** (`web/`): React + TypeScript (Vite) with `react-router` as the only extra runtime dependency.
  In development the Vite server forwards `/api`; in Docker nginx does the same.
- **Security**: JWT (HS256, 60 minutes), roles Admin / Staff / Customer, secure-by-default authorization,
  same error for every failed login, login rate limit, secrets only in user-secrets or `.env`.

Details: [docs/architecture.md](docs/architecture.md) and the decision log [docs/decisions.md](docs/decisions.md).

## Preventing double bookings

A staff member must never have two overlapping appointments, and neither may a customer. Checking first
and inserting afterwards is not enough: two requests can both pass the check before either inserts.

Each booking or reschedule therefore runs in one database transaction:

1. Lock the customer's row, then the staff member's row: `SELECT ... WITH (UPDLOCK, ROWLOCK)`.
   A second request for the same staff member waits here until the first one commits.
2. Check the rules: in the future, inside working hours, on the slot grid, no overlap for the staff
   member or the customer (half-open intervals, so 10:00–10:30 and 10:30–11:00 are both allowed).
3. Insert or update, commit, which releases the locks.

Why this way (alternatives in [D-07](docs/decisions.md#d-07-prevent-double-booking-with-a-per-staff-row-lock)):

- Only requests for the **same** staff member wait for each other; everyone else books in parallel.
- A unique index would only catch identical start times, not overlaps such as 10:00–11:00 and 10:30–11:30.
- The lock order is always customer → staff, so our own transactions cannot deadlock each other.
- Admin operations that could invalidate appointments (deactivating a staff member, changing working
  hours) take the same staff lock, so they cannot race with a booking either.
- If a lock cannot be obtained in time, the API returns **503** with `Retry-After`; if the time was taken,
  **409**, and the UI reloads the free times.

The concurrency tests start up to 25 requests at the same moment against a real SQL Server. With the
lock removed they fail (for example 12 of 25 bookings for the same slot succeeded); with it, exactly one
wins. See [D-38](docs/decisions.md#d-38-concurrency-is-proven-by-tests-that-fail-without-the-lock).

## Notifications (mock WhatsApp)

> **No real messages are sent.** The only notification sender in this repository is a mock that writes the
> message to the API log. There is no WhatsApp account, phone number or access token anywhere in the project.

When an appointment is booked, rescheduled or cancelled (by anyone: customer, staff or admin), the customer
gets a Turkish message if they have a phone number, for example:

```
[MOCK WhatsApp, not sent] Booked for appointment 42 to +**********67: Merhaba Ayşe Yılmaz, randevunuz
oluşturuldu: Saç kesimi, Ali Kaya, 10 Aralık 2026 Perşembe 10:00.
```

How it works:

1. The booking transaction commits first; this also releases the row locks.
2. Only then is the message put into an in-memory queue. The HTTP response does not wait for it.
3. A background service takes messages from the queue and calls `INotificationSender`. A failing or slow
   sender is logged and skipped (10 s timeout); the appointment is never affected.
4. Customers without a phone number get no message; everything else works as usual.
5. Logs never contain a full phone number, only the last two digits (`+**********67`).

Limitations: messages still in the queue are lost if the API stops, and failed sends are not retried. A
transactional outbox table would fix both and is the next step if notifications become critical.

A real implementation would add a second `INotificationSender` that calls the **official WhatsApp Business
Platform (Cloud API)** with pre-approved message templates, with its token in user-secrets / `.env`. It is
deliberately not included. Details: [D-52 – D-54](docs/decisions.md#d-52-notifications-are-queued-after-the-commit-and-sent-in-the-background).

## Run with Docker

Starts SQL Server, the API and the web app. Requires Docker with Compose v2.

1. Create the settings file and fill in the values (comments in the file explain each one):

   ```powershell
   Copy-Item .env.example .env
   ```

   `.env` is ignored by git; only `.env.example` (with empty values) is in the repository.

2. Build and start:

   ```powershell
   docker compose up --build -d
   ```

3. Open <http://localhost:8080> (or the `WEB_PORT` from `.env`). The first start takes a minute: SQL
   Server initialises, then the API applies the migrations and creates the admin from
   `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD`.

4. Check the API: <http://localhost:8080/api/health> should answer `Healthy`.

Stop with `docker compose down` (data stays in the `db-data` volume) or `docker compose down --volumes`
(deletes the database).

Notes:

- Only the web port is published. The API and SQL Server are reachable only inside the Compose network.
- The API runs in the `Production` environment, so Swagger is off. Use local development for Swagger.
- There is no HTTPS in this setup. In a real deployment TLS is terminated in front of nginx.
- The API connects as `sa` to keep the setup short; a real deployment would use a dedicated login.

## Demo data (optional)

A fresh installation starts empty. To look around quickly, let the API add sample data on startup. It runs
**only when the database has no services yet**, so an existing database is never changed, and running it again
adds nothing. All data goes through the normal application code, so every booking rule applies.

| Key (user-secrets) | Docker (`.env`) | Meaning |
|---|---|---|
| `Database:SeedDemoData` | `SEED_DEMO_DATA` | `true` to switch it on (default `false`) |
| `DemoData:Password` | `DEMO_PASSWORD` | password of every demo account, at least 8 characters |

Without a password nothing is added and the API logs a warning. Local development, for an **empty** database:

```powershell
dotnet user-secrets set "Database:SeedDemoData" "true" --project src/AppointmentSystem.Api
```

```powershell
dotnet user-secrets set "DemoData:Password" "<demo-password>" --project src/AppointmentSystem.Api
```

What you get (made-up people; `example.com` addresses never receive mail; no phone numbers):

| Account | Role | Details |
|---|---|---|
| `elif.yildiz@example.com` | Staff (Kuaför) | Saç kesimi, Saç boyama, Fön; Mon–Sat 09:00–18:00 |
| `can.aydin@example.com` | Staff (Berber) | Saç kesimi, Sakal tıraşı; Tue–Sat 10:00–19:00 |
| `zeynep.koc@example.com` | Staff (Cilt bakım uzmanı) | Cilt bakımı, Fön; Mon–Fri 09:00–17:00 |
| `ayse.demir@example.com`, `mehmet.kaya@example.com`, `deniz.sahin@example.com` | Customer | 7 appointments in total on the coming working days |

Five services: Saç kesimi, Sakal tıraşı, Saç boyama, Fön, Cilt bakımı. The admin account still comes from
`SeedAdmin:*`. To start over, use a new database name (or `docker compose down --volumes` with Docker).

## Local development

Prerequisites:

| Tool | Version |
|---|---|
| .NET SDK | 10.0 |
| SQL Server | 2022 (Developer / Express), or any reachable instance |
| Node.js | see [.nvmrc](.nvmrc) |

Run all commands from the repository root.

### 1. Restore tools

```powershell
dotnet tool restore
```

Installs the pinned `dotnet-ef` version from [dotnet-tools.json](dotnet-tools.json).

### 2. Configure secrets

Settings that differ per machine or are secret are **not** in the repository. In development they are
stored with [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), in your user
profile (`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`), outside the repository.

| Key | Required | Example / rule |
|---|---|---|
| `ConnectionStrings:AppointmentSystem` | yes | see below |
| `Jwt:SigningKey` | yes | random, at least 32 characters |
| `SeedAdmin:Email` | no | first admin account, created at startup if no admin exists |
| `SeedAdmin:Password` | no | at least 8 characters |
| `Database:SeedDemoData`, `DemoData:Password` | no | optional sample data, see [Demo data](#demo-data-optional) |

```powershell
dotnet user-secrets set "ConnectionStrings:AppointmentSystem" "Server=.;Database=AppointmentSystem;Trusted_Connection=True;TrustServerCertificate=True" --project src/AppointmentSystem.Api
```

`Server=.` is the local default SQL Server instance with Windows authentication. Use `Server=.\SQLEXPRESS`
for SQL Server Express.

Generate and store a random signing key without printing it:

```powershell
$bytes = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project src/AppointmentSystem.Api
```

```powershell
dotnet user-secrets set "SeedAdmin:Email" "<admin-email>" --project src/AppointmentSystem.Api
```

```powershell
dotnet user-secrets set "SeedAdmin:Password" "<admin-password>" --project src/AppointmentSystem.Api
```

Check which keys are set (this also prints the values, so do not share the output):

```powershell
dotnet user-secrets list --project src/AppointmentSystem.Api
```

### 3. Create the database

```powershell
dotnet tool run dotnet-ef database update --project src/AppointmentSystem.Api
```

In development migrations are applied by hand on purpose; only Docker applies them at startup.

### 4. Run the API

```powershell
dotnet run --project src/AppointmentSystem.Api --launch-profile http
```

Open <http://localhost:5236/swagger>. The admin account is created on the first start after
`SeedAdmin:*` is set.

### 5. Run the web app

Requires Node.js (version in `.nvmrc`; with nvm: `nvm use`). Keep the API from step 4 running, then in a
second terminal:

```powershell
cd web
npm install
npm run dev
```

Open <http://localhost:5173>. The Vite dev server forwards every `/api/...` request to the API at
`http://localhost:5236`, so the browser sees a single origin and no CORS setup is needed. If the API runs
on another address, start Vite with `$env:API_URL = "http://localhost:<port>"; npm run dev`.

Log in as the admin to create a service and a staff member with working hours ("Hizmetler",
"Personel"); then the booking page offers free times.

Other commands in `web/`: `npm run build` (type check + production build), `npm run lint`.

## Tests and CI

```powershell
dotnet test
```

| Project | What it covers |
|---|---|
| `tests/AppointmentSystem.UnitTests` | Slot calculation, overlap rules, working hours validation, time zones, tokens, notification texts and phone masking |
| `tests/AppointmentSystem.IntegrationTests` | The real API in memory against a real SQL Server: auth and roles, every endpoint, migrations and collation, concurrency (parallel bookings), lock timeouts, login rate limit, forwarded headers behind a proxy, notifications (sent after commit, failures and missing phone numbers do not affect bookings) |

Integration tests create a temporary database `AppointmentSystem_Tests_<guid>` on the local default
instance (`.`) with Windows authentication and drop it afterwards. To use another server, set the
`TEST_SQLSERVER` environment variable to a connection string without a database name.

[GitHub Actions](.github/workflows/ci.yml) runs three jobs on every push to `main` and every pull request:

| Job | Steps |
|---|---|
| Backend | build, unit tests, integration tests against a SQL Server container (password generated per run) |
| Web | `npm ci`, lint, type check and build |
| Docker | build both images, `docker compose up`, smoke test through nginx: health check, web pages, migrations and admin login, rate limit with a forged `X-Forwarded-For` |

## Troubleshooting

**`Connection string 'AppointmentSystem' is missing` or `Jwt:SigningKey is missing`**

- User-secrets are only loaded when the environment is `Development`. The `http`/`https` launch profiles
  and Visual Studio set it; a plain `dotnet bin/.../AppointmentSystem.Api.dll` does not.
- Secrets belong to your Windows user and to the project's `UserSecretsId` (in
  `src/AppointmentSystem.Api/AppointmentSystem.Api.csproj`). A different Windows account, another machine,
  or a tool running in an isolated environment does not see them. Set them again in your own shell.
- Run `dotnet user-secrets list --project src/AppointmentSystem.Api` to check what is stored.

**The web app shows "Sunucuya ulaşılamadı"**: the API is not running or not on port 5236 (the Vite
proxy then answers 502). Start the API (step 4) or set `API_URL`.

**Cannot connect to SQL Server**: check that the SQL Server service is running and that the
server name in the connection string matches your instance (`.` or `.\SQLEXPRESS`).

**`docker compose up` says `Set MSSQL_SA_PASSWORD in .env`**: `.env` is missing or a required value is
empty. Copy `.env.example` to `.env` and fill it in.

**The `db` container never becomes healthy**: the SA password does not meet SQL Server's rules (at least
8 characters, three of upper case, lower case, digits, symbols). Check with `docker compose logs db`,
fix `.env`, then `docker compose down --volumes` and start again.

**`Pool overlaps with other one on this address space`**: the Compose network uses `172.30.0.0/24`. If
that range is taken on your machine, change the subnet, the web container's `ipv4_address` and
`ReverseProxy__KnownProxies__0` in `docker-compose.yml` together.

## Documentation

- [Architecture](docs/architecture.md)
- [Database](docs/database.md)
- [API endpoints](docs/api.md)
- [Decision log](docs/decisions.md)
- [Progress](docs/progress.md)

## License

See [LICENSE](LICENSE).
