# Architecture

Appointment booking system for service businesses (beauty salons, clinics, ...).
This document describes the overall shape of the system. Individual decisions and
the alternatives that were rejected are recorded in [decisions.md](decisions.md).

Related documents:
- [database.md](database.md): tables, relationships, indexes
- [api.md](api.md): HTTP endpoints and authorization rules
- [progress.md](progress.md): stage-by-stage progress

## Overview

```mermaid
flowchart LR
    Browser["React + TypeScript SPA (Vite)"] -- "HTTPS / JSON + JWT" --> Api["ASP.NET Core Web API (.NET 10)"]
    Api -- "EF Core" --> Db[("SQL Server")]
    Api -- "queue → INotificationSender" --> Notify["Mock WhatsApp sender (logs only)"]
```

- **Frontend** is a single-page application. It only talks to the API.
- **API** handles authentication, authorization, business rules and persistence.
- **Database** is SQL Server. It is also the final guard against double booking
  (see "Preventing double booking" below).

## Repository layout

```
appointment-system/
├── src/
│   └── AppointmentSystem.Api/          # ASP.NET Core Web API (single project)
│       ├── Domain/                     # Entities and enums (User, Staff, Service, Appointment, ...)
│       ├── Data/                       # AppDbContext, entity configurations, migrations, seeding
│       ├── Features/                   # One folder per feature, each with controller + service + DTOs
│       │   ├── Auth/
│       │   ├── Services/
│       │   ├── Staff/                  # Staff, staff services, working hours
│       │   ├── Availability/
│       │   └── Appointments/
│       ├── Notifications/              # INotificationSender, mock sender, queue + background dispatcher
│       ├── Common/                     # Error handling, reverse proxy, health check, shared helpers
│       ├── Dockerfile                  # API image (build context: repository root)
│       └── Program.cs
├── tests/
│   ├── AppointmentSystem.UnitTests/         # Pure logic (slot calculation, rules), no database
│   └── AppointmentSystem.IntegrationTests/  # Real HTTP pipeline + real SQL Server
├── web/                                # React + TypeScript (Vite); Dockerfile + nginx.conf for the web image
├── docs/                               # Architecture, decisions, progress
├── .github/workflows/ci.yml            # CI: backend + tests, web, Docker smoke test
├── docker-compose.yml                  # SQL Server + API + web (nginx)
├── .env.example                        # Settings for Compose (copy to .env, never committed)
├── AppointmentSystem.slnx
├── dotnet-tools.json                   # Local tool manifest (dotnet-ef pinned)
└── .nvmrc                              # Node version for the frontend
```

### Why one API project organised by feature

The backend is a single project with **feature folders**. Everything about
appointments (controller, service class, request/response types) lives in
`Features/Appointments`. A reader can open one folder and see the whole feature.

Layers still exist inside the project:

| Layer | Responsibility | Example |
|---|---|---|
| Controller | HTTP: routing, model binding, status codes, `[Authorize]` | `AppointmentsController` |
| Service | Business rules, transactions | `AppointmentService.BookAsync` |
| Data | EF Core `AppDbContext` | `db.Appointments` |

Controllers stay thin. Services use `AppDbContext` directly; there is no generic
repository on top of EF Core (see decision D-03).

## Key technical design

### Authentication and roles

- Users log in with email + password and receive a **JWT access token**.
- Passwords are hashed with ASP.NET Core's `PasswordHasher<T>` (PBKDF2), not stored in plain text.
- Each user has exactly **one role**: `Admin`, `Staff` or `Customer`. The role is a claim in the token.
- Endpoints are protected with `[Authorize(Roles = ...)]`. Ownership rules
  ("a customer can only cancel their own appointment") are checked in the service layer.
- Customers can register themselves. The register request has **no role field**; the server
  always assigns `Customer`. Sending `"role": "Admin"` in the JSON has no effect (the request
  type does not contain the property, so it is never bound — protection against mass assignment).
- Staff accounts are created by an admin. There is no endpoint that creates an admin.
- **First admin:** at startup the API checks whether any admin exists. If not, and
  `SeedAdmin:Email` and `SeedAdmin:Password` are configured (user-secrets in development,
  environment variables / `.env` elsewhere), it creates that admin. If they are not configured,
  it logs a warning and starts without an admin. The password never appears in the repository;
  only placeholder names appear in `.env.example`.

Implementation (stage 3), all in `Features/Auth`:

| Piece | What it does |
|---|---|
| `TokenService` | Creates an HS256-signed JWT with `sub` (user id), `email`, `name`, `role`; lifetime `Jwt:AccessTokenMinutes` (60). |
| `AuthSetup` | JWT bearer validation (issuer, audience, key, algorithm, lifetime with 30 s clock skew), fallback policy, login rate limiter, options validated at startup. |
| `AuthService` | Register (always Customer, 409 on duplicate email even under a race thanks to the unique index), login, current user. |
| `AdminSeeder` | Creates the first admin from `SeedAdmin:*` if no admin exists; never promotes an existing user. |

- **Secure by default:** a fallback authorization policy requires an authenticated user for every
  endpoint that is not explicitly `[AllowAnonymous]`. Forgetting `[Authorize]` cannot expose an endpoint.
- **No user enumeration at login:** unknown email, wrong password and inactive account return the same
  401 message, and for an unknown email a dummy hash is still verified so the response time is similar.
  (Registration does reveal that an email exists through 409; that trade-off is accepted for usability.)
- **Login rate limit:** ASP.NET Core's built-in rate limiter, fixed window, 5 attempts per 60 seconds per
  client IP (configurable under `RateLimiting:Login`). Excess attempts get 429 + `Retry-After`.
  The counters are in memory (per API instance). Behind the reverse proxy the client IP comes from
  `X-Forwarded-For`, accepted only from the proxies in `ReverseProxy:KnownProxies` (D-49).
- **Startup validation:** missing or short `Jwt:SigningKey` (< 32 characters) stops the API at startup with a
  message telling which user-secret to set.
- **Known limitation:** no refresh tokens and no token revocation. A deactivated user's token stays valid
  until it expires (at most 60 minutes), but `/api/auth/me` and later ownership checks read the user from the database.

### Error handling

Services throw small exception types for **expected** errors (`BusinessRuleException` → 400,
`NotFoundException` → 404, `ConflictException` → 409). `AppExceptionHandler` turns them into ProblemDetails.
Any other exception is a bug and becomes a generic 500 without internal details.

### Time handling

- The business works in **one configured time zone** (`Business:TimeZone`, e.g. `Europe/Istanbul`).
- Working hours are stored as **local time of day** (`time` columns), because "Monday 09:00–18:00"
  is a local concept.
- Appointment start/end instants are stored in **UTC** (`datetime2`).
- The API returns `DateTimeOffset` values in ISO 8601 with an offset, so the client never guesses.
- Code gets "now" from `TimeProvider` (built into .NET), so tests can control the clock.

### Availability (free slot) calculation

For a given staff member, service and local date:

1. Find the staff member's working hours for that weekday. No working hours → no slots.
2. Generate candidate start times from the shift start, every `SlotIntervalMinutes` (default 15).
3. Keep a candidate only if `[start, start + service duration)`:
   - ends before or at the shift end,
   - is in the future,
   - does not overlap any **scheduled** (not cancelled) appointment of that staff member.

Intervals are **half-open**: `[start, end)`. The end minute is not part of the appointment.
Two intervals overlap when `existing.Start < new.End && new.Start < existing.End`.
So `10:00–10:30` and `10:30–11:00` do **not** overlap and can be booked back to back.
Only appointments with status `Scheduled` count; **cancelled appointments never block a slot**.
This logic is a pure function and is covered by unit tests.

### Booking rules (create and reschedule)

Create and reschedule run **the same validation and the same locking code**. A request is
rejected when any of these is true:

| Rule | Status |
|---|---|
| Start is not in the future (compared with `TimeProvider` "now") | 400 |
| Start is not on the slot grid (shift start + n × `SlotIntervalMinutes`) | 400 |
| `[start, end)` is not completely inside the staff member's working hours for that local day (or it is a day off) | 400 |
| Staff member is inactive or does not offer the service; service is inactive (create only) | 400 |
| Overlaps another **scheduled** appointment of the **same staff member** | 409 |
| Overlaps another **scheduled** appointment of the **same customer** (with any staff member) | 409 |

Duration and price are taken from the service **once, at booking time**, and stored on the
appointment (`EndUtc`, `Price`). Changing a service later does not change existing appointments.
A rescheduled appointment keeps its original duration and price.

**Reschedule with a different staff member:** the request may contain an optional `staffId`.
The new staff member must be active and offer the appointment's service. The lock is taken on
the **target** staff member (the one whose calendar receives the appointment). Freeing a slot on
the old staff member's calendar needs no lock: making a slot free can never cause a double booking.
The appointment being moved is excluded from the overlap checks (moving 10:00 → 10:15 with a
45-minute service must not conflict with itself).

### Preventing double booking (including concurrent requests)

Checking "is the slot free?" and then inserting is not enough: two requests can both
pass the check before either inserts (a race condition). The booking therefore runs
inside a database transaction that **locks rows first, always in the same order**:

```sql
BEGIN TRAN;
SELECT Id FROM Users WITH (UPDLOCK, ROWLOCK) WHERE Id = @customerId; -- 1. customer
SELECT Id FROM Staff WITH (UPDLOCK, ROWLOCK) WHERE Id = @staffId;    -- 2. target staff member
-- check overlap for the staff member and for the customer
-- insert (or update, for reschedule) the appointment
COMMIT;                                                               -- locks released
```

- Requests for the **same** staff member are processed one at a time. The second one
  sees the first appointment and gets **409 Conflict**.
- The customer lock does the same for one customer booking two staff members at the same
  moment (two browser tabs).
- Requests for **different** staff members and different customers do not block each other.
- The lock order is fixed (customer, then staff). Every transaction waits in the same order,
  so two transactions cannot each hold the lock the other one needs (no deadlock cycle).

Implementation: `Data/RowLocks.cs` (the two `SELECT ... WITH (UPDLOCK, ROWLOCK)` statements, which refuse
to run outside a transaction) and `Features/Appointments/AppointmentService.cs`. All checks (staff active,
offers the service, working hours, overlaps) run **after** the locks are taken, so they read the latest
committed data.

**Other writers use the same staff lock.** Deactivating a staff member (D-35) and changing working hours
(D-36) also lock the staff row before they check "are there upcoming appointments / do they still fit?".
Otherwise a booking could slip in between their check and their save:

```
Without the shared lock                     With the shared lock
admin:   check → no appointments            admin:   LOCK staff → check → save → COMMIT
booking: check → staff active → INSERT      booking: LOCK staff (waits) ............ → staff inactive → 400
admin:   save IsActive = false
result:  inactive staff with an appointment result:  consistent
```

**Cancel takes no row lock:** freeing a slot can never cause a double booking. A parallel cancel and
reschedule of the *same* appointment is caught by its `rowversion` (optimistic concurrency) → 409.

**Deadlocks and timeouts.** If a transaction waits for a lock longer than the command timeout (30 s by
default), SQL Client throws a timeout (error -2). If SQL Server detects a deadlock it rolls back one of the
transactions (error 1205, "deadlock victim"). In both cases nothing was saved, and `AppExceptionHandler`
returns **503 Service Unavailable** with `Retry-After: 1` and a ProblemDetails body, instead of a 500.
The fixed lock order (customer → staff, and the admin operations lock only the staff row) means our own
transactions cannot form a deadlock cycle; 503 is the safety net. The API does not retry by itself.

**Tests** (`ConcurrencyTests`, `LockTimeoutTests`), all against real SQL Server:

| Test | Expectation |
|---|---|
| 25 parallel requests for the same slot | exactly 1 × 201, 24 × 409, one row in the database |
| 25 parallel overlapping requests with different start times | exactly 1 × 201 |
| One customer, 8 staff members, same time, in parallel | exactly 1 × 201 |
| Deactivation racing with 6 bookings, 16 rounds | never "inactive staff with upcoming appointments" |
| Working-hours change racing with 6 bookings, 16 rounds | never "appointment outside the saved hours" |
| Staff lock held by another transaction, 2 s command timeout | 503 + `Retry-After`, nothing saved, retry → 201 |

The race tests release all requests at once from a gate and start the admin operation 0–7.5 ms later in
each round, so that both orders really happen. With the lock hints removed, all six tests fail
(e.g. 12 of 25 bookings for the same slot succeeded).

Alternatives (unique index, serializable isolation, optimistic concurrency, slot table)
and why they were not chosen are in decision D-07.

### Ownership (who can see and change what)

| Role | Sees | Can cancel | Can reschedule |
|---|---|---|---|
| Customer | own appointments | own | own |
| Staff | appointments assigned to them | assigned to them | – |
| Admin | all | all | all |

Ownership is checked in the service layer, by filtering queries with the caller's id from the token,
never with an id sent by the client. Accessing someone else's appointment returns **404**
(not 403), so a caller cannot discover which appointment ids exist.

### Error responses

All errors use the standard **ProblemDetails** format (RFC 9457):

| Status | When |
|---|---|
| 400 | Validation failed (missing fields, end before start, ...) |
| 401 | No or invalid token, or failed login |
| 403 | Valid token, but not allowed (wrong role or not the owner) |
| 404 | Resource does not exist (or is not visible to the caller) |
| 409 | Slot already taken, or business rule conflict |
| 429 | Too many login attempts |

### Notifications

The customer is notified when an appointment is booked, rescheduled or cancelled (D-52 – D-54).

```
AppointmentService ── commit (locks released) ──► AppointmentNotifier ──► NotificationQueue (in memory)
                                                    reads the phone,                 │
                                                    skips if there is none           ▼
                                               NotificationDispatcher (BackgroundService, one at a time,
                                               10 s timeout, errors logged) ──► INotificationSender
                                                                                 └ LoggingNotificationSender (mock)
```

- `AppointmentNotifier` runs after the commit and refuses to run inside a transaction. It never throws for
  expected problems (no phone number, full queue, database error while reading the phone).
- The request only writes to the queue; it never waits for a send.
- `LoggingNotificationSender` is the default and only sender: it sends nothing and logs the Turkish text with the
  phone number masked (`PhoneMask`). A real sender would use the official WhatsApp Business Platform (Cloud API)
  with message templates; none is included and no account or token is used.
- Messages in the queue are lost when the API stops; failed sends are not retried (an outbox table would add both).

### Configuration and secrets

| Setting | Development | CI | Docker Compose |
|---|---|---|---|
| DB connection string | `dotnet user-secrets` | generated per run (`TEST_SQLSERVER`) | built from `.env` (`MSSQL_SA_PASSWORD`) |
| JWT signing key | `dotnet user-secrets` | random per test run / generated `.env` | `.env` |
| Seed admin password | `dotnet user-secrets` | random per test run / generated `.env` | `.env` |
| Demo data password (optional) | `dotnet user-secrets` | random per test run | `.env` (`DEMO_PASSWORD`) |

`appsettings.json` contains only non-secret defaults. `.env.example` documents the
required variables with empty values; Compose refuses to start while a required one is empty.

### Deployment with Docker Compose (stage 7)

```
 host :8080 ──► web (nginx, 172.30.0.10) ──/api/──► api :8080 ──► db :1433
                 React build files                  ASP.NET Core    SQL Server 2022
```

- Three containers on one internal network; only nginx publishes a port. The API image is the ASP.NET Core
  runtime image running as a non-root user; the web image is nginx with the Vite build output.
- The API applies the EF Core migrations on startup (`Database:MigrateOnStartup=true`, only set in Compose,
  D-48), then seeds the admin. The `db` health check makes the API wait until SQL Server accepts logins.
- Optional demo data (D-55): with `Database:SeedDemoData=true` the API fills a database that has no services yet,
  through the normal application services, after the admin seed. Off by default everywhere.
- nginx overwrites `X-Forwarded-For` with the address it saw; the API trusts the header only from nginx's
  fixed address (D-49), so the login rate limit counts real clients.
- `GET /api/health` checks API + database (D-51); CI calls it through nginx.
- No TLS inside the stack (D-22): a real deployment terminates HTTPS in front of nginx.

### Frontend (web/)

- React + TypeScript (Vite), `react-router` for pages; data with `fetch` (D-43). Structure: see `web/README.md`.
- Development: Vite on `localhost:5173` forwards `/api` to the API (D-41).
- The token is kept in `sessionStorage` (D-40); every request sends it as `Authorization: Bearer`. A 401 on such a
  request or the token's expiry ends the session and sends the user to the login page.
- All times are shown in the business time zone from `GET /api/business` (D-42), never in the browser's zone.
- `RequireAuth` only hides pages; the API still checks the token and the role on every request.
- Customer pages (6a): booking (service → staff → date/slot → confirm; anonymous until confirming), my appointments
  (upcoming / past and cancelled, cancel with a confirm step), reschedule (new time and optionally another staff
  member; the appointment itself is excluded from the busy list, D-44), login, register.
- Staff and admin pages (6b, D-46): the menu depends on the role and `/` sends staff and admins to `/schedule`.
  - Staff: `/schedule` (own upcoming appointments grouped by day, cancel), `/my-hours` (own working hours).
  - Admin: `/schedule` (all appointments, staff filter, cancel and reschedule), `/admin/services` (create, edit,
    deactivate / activate), `/admin/staff` and `/admin/staff/{id}` (create, edit, services, working hours, deactivate).
- The availability response includes the shift, so the UI tells "staff member does not work this day" apart from
  "day is full".
- `useLoad` keeps the previous data while reloading the same key, so a refresh after saving does not unmount forms.
- Look and feel (stage 9, D-57, D-58): one theme of CSS variables in `index.css`, Outfit font bundled with the app,
  `Page` for the purple page header (hero variant on the booking page), CSS-only animations that are switched off
  under `prefers-reduced-motion`.

### Testing strategy

| Kind | Project | Database | What it covers |
|---|---|---|---|
| Unit | `UnitTests` | none | Slot calculation, overlap rules, time zone conversion |
| Integration | `IntegrationTests` | real SQL Server, one throw-away database per test run | HTTP pipeline, auth/roles, EF mappings, booking + concurrency |

Integration tests use `WebApplicationFactory` and read the SQL Server connection string from
the `TEST_SQLSERVER` environment variable. If it is not set, they use the local default
instance (`.`) with Windows authentication. In GitHub Actions a SQL Server container is started with
`docker run` and a password generated for that run (D-50).

Planned tests for the business rules (added in the stage that implements the rule):

| Rule | Test |
|---|---|
| Back-to-back appointments | `10:00–10:30` then `10:30–11:00` both succeed |
| Cancelled does not block | book, cancel, book the same slot again → succeeds |
| Staff overlap | second overlapping booking for same staff → 409 |
| Customer overlap | same customer, same time, different staff → 409 |
| Concurrency | N parallel requests for the same slot → exactly 1 × 201, rest 409 |
| Reschedule | to a free slot → 200; onto another appointment → 409; to another staff member who does not offer the service → 400 |
| Past / outside hours / off-grid | → 400 |
| Ownership | customer B cannot list, get, cancel or reschedule customer A's appointment (404); list returns only own |
| Register | body containing `"role": "Admin"` still creates a `Customer` |
| Snapshot | change service duration and price → existing appointment unchanged |
