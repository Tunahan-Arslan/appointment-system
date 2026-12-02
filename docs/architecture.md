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
    Api -- "INotificationSender" --> Notify["Mock sender (later: WhatsApp Business API)"]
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
│       ├── Notifications/              # INotificationSender + mock implementation
│       ├── Common/                     # Error handling, clock abstraction, shared helpers
│       └── Program.cs
├── tests/
│   ├── AppointmentSystem.UnitTests/         # Pure logic (slot calculation, rules), no database
│   └── AppointmentSystem.IntegrationTests/  # Real HTTP pipeline + real SQL Server
├── web/                                # React + TypeScript (Vite)
├── docs/                               # Architecture, decisions, progress
├── .github/workflows/                  # CI (build + tests, SQL Server service container)
├── docker-compose.yml                  # API + SQL Server + web (stage 7)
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
- Customers can register themselves. Staff accounts are created by an admin.
  The first admin is seeded at startup from configuration (user-secrets / environment
  variables), never from a value committed to the repository.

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

Two intervals overlap when `existing.Start < new.End && new.Start < existing.End`.
This logic is a pure function and is covered by unit tests.

### Preventing double booking (including concurrent requests)

Checking "is the slot free?" and then inserting is not enough: two requests can both
pass the check before either inserts (a race condition). The booking therefore runs
inside a database transaction that **locks the staff member's row first**:

```sql
BEGIN TRAN;
SELECT Id FROM Staff WITH (UPDLOCK, ROWLOCK) WHERE Id = @staffId;  -- second request waits here
-- check overlap with existing scheduled appointments
-- insert the appointment
COMMIT;                                                             -- lock released
```

- Requests for the **same** staff member are processed one at a time. The second one
  sees the first appointment and gets **409 Conflict**.
- Requests for **different** staff members do not block each other.
- Rescheduling uses the same lock and excludes the appointment being moved from the overlap check.

This is verified by an integration test that sends many parallel booking requests for
the same slot against real SQL Server and asserts that exactly one succeeds.
Alternatives (unique index, serializable isolation, optimistic concurrency, slot table)
and why they were not chosen are in decision D-07.

### Error responses

All errors use the standard **ProblemDetails** format (RFC 9457):

| Status | When |
|---|---|
| 400 | Validation failed (missing fields, end before start, ...) |
| 401 | No or invalid token |
| 403 | Valid token, but not allowed (wrong role or not the owner) |
| 404 | Resource does not exist (or is not visible to the caller) |
| 409 | Slot already taken, or business rule conflict |

### Notifications

Business code depends only on an `INotificationSender` interface. A mock implementation
logs the message. A real WhatsApp implementation (official WhatsApp Business Cloud API only)
can be added later without touching the booking logic.

### Configuration and secrets

| Setting | Development | CI | Docker Compose |
|---|---|---|---|
| DB connection string | `dotnet user-secrets` | workflow env variable | `.env` (not committed) |
| JWT signing key | `dotnet user-secrets` | workflow env variable | `.env` |
| Seed admin password | `dotnet user-secrets` | workflow env variable | `.env` |

`appsettings.json` contains only non-secret defaults. `.env.example` documents the
required variables with placeholder values.

### Testing strategy

| Kind | Project | Database | What it covers |
|---|---|---|---|
| Unit | `UnitTests` | none | Slot calculation, overlap rules, time zone conversion |
| Integration | `IntegrationTests` | real SQL Server, one throw-away database per test run | HTTP pipeline, auth/roles, EF mappings, booking + concurrency |

Integration tests use `WebApplicationFactory` and read the SQL Server connection string from
configuration: the local default instance (`.`) during development, a SQL Server service
container in GitHub Actions.
