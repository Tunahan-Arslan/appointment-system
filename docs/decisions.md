# Decision log

Short records of the important decisions: what was chosen, why, and what was rejected.
New decisions are appended at the end of each stage.

| ID | Stage | Decision |
|---|---|---|
| D-01 | 0 | Local SQL Server 2022 for development |
| D-02 | 1 | Single API project with feature folders |
| D-03 | 1 | No repository pattern on top of EF Core |
| D-04 | 1 | Custom user table + JWT instead of full ASP.NET Core Identity |
| D-05 | 1 | One role per user, stored as a column |
| D-06 | 1 | UTC instants for appointments, local time for working hours |
| D-07 | 1 | Prevent double booking with a per-staff row lock |
| D-08 | 1 | Integration tests against real SQL Server |
| D-09 | 1 | Controllers instead of Minimal APIs |
| D-10 | 1 | int identity keys |
| D-11 | 1 | Pinned tool versions (`dotnet-tools.json`, `.nvmrc`) |

---

### D-01 Local SQL Server 2022 for development
- **Chosen:** the local default SQL Server 2022 instance (`.`) with Windows authentication.
- **Why:** already installed. Docker is not available on the development machine.
- **Rejected:** LocalDB (behaves differently from a real server, for example in locking).
  Docker container (not installed). Docker is validated in GitHub Actions instead.

### D-02 Single API project with feature folders
- **Chosen:** `AppointmentSystem.Api` with `Features/<Feature>` folders, plus separate unit and integration test projects.
- **Why:** the domain is small. One project is easy to navigate and explain. Code that changes together stays together.
- **Rejected:** Clean Architecture with 4 projects (Domain / Application / Infrastructure / Api).
  It adds indirection and mapping code without real benefit at this size. It can be split later
  if the project grows, since the folders already separate the concerns.

### D-03 No repository pattern on top of EF Core
- **Chosen:** services use `AppDbContext` directly.
- **Why:** `DbContext` already is a unit of work and `DbSet` already is a repository.
  A generic wrapper hides useful EF features (projection, `AsNoTracking`, transactions).
- **Rejected:** generic `IRepository<T>`. Testability is covered by integration tests
  against a real database instead of mocking data access.

### D-04 Custom user table + JWT instead of full ASP.NET Core Identity
- **Chosen:** own `Users` table, `PasswordHasher<T>` for hashing, JWT bearer authentication.
- **Why:** we need only email + password login and a role. Every line is understandable and explainable.
- **Rejected:** full ASP.NET Core Identity (many tables and features we do not use).
  External identity provider (Auth0, Entra ID): overkill for a portfolio project.
- **Known limitation:** no refresh tokens. The access token has a limited lifetime and the user logs in again.

### D-05 One role per user, stored as a column
- **Chosen:** `Users.Role` enum column, emitted as a role claim.
- **Why:** the three roles are mutually exclusive in this domain.
- **Rejected:** `Roles` + `UserRoles` tables (many-to-many). Not needed now.

### D-06 UTC instants for appointments, local time for working hours
- **Chosen:** `Appointments.StartUtc/EndUtc` in UTC. `WorkingHours` as local `time`. One configured business time zone.
- **Why:** an appointment is a point in time, so UTC is unambiguous. Working hours are a local
  rule ("opens at 09:00") and must not shift when daylight saving changes.
- **Rejected:** storing local date-times everywhere (ambiguous during DST changes).
  `datetimeoffset` columns (an offset is not a time zone, it does not help with working hours).

### D-07 Prevent double booking with a per-staff row lock
- **Chosen:** in a transaction, `SELECT ... FROM Staff WITH (UPDLOCK, ROWLOCK) WHERE Id = @staffId`,
  then check overlap, then insert. Same for reschedule.
- **Why:** it serialises bookings per staff member only, so it is correct under concurrency,
  simple to explain and does not slow down other staff members.
- **Rejected:**
  - *Check then insert without a lock:* race condition, two requests can both pass the check.
  - *Unique index on `(StaffId, StartUtc)`:* only catches identical start times, not overlaps such as 10:00–11:00 vs 10:30–11:30.
  - *Serializable isolation on the overlap query:* works, but relies on key-range locks that depend on indexes and causes more deadlocks.
  - *Optimistic concurrency only:* there is no single existing row both requests update, so there is nothing to detect the conflict on.
  - *Pre-generated slot table with a unique constraint:* rigid when service durations differ, and a lot of rows.
  - *`sp_getapplock`:* also valid, but an extra concept. The staff row is a natural lock target.

### D-08 Integration tests against real SQL Server
- **Chosen:** `WebApplicationFactory` + real SQL Server, a fresh database per test run.
- **Why:** the concurrency guarantee depends on SQL Server locking. Fakes cannot prove it.
- **Rejected:** EF Core InMemory provider (no transactions or locks, Microsoft discourages it for testing).
  SQLite (different SQL and locking behaviour). Testcontainers (requires Docker locally).

### D-09 Controllers instead of Minimal APIs
- **Chosen:** `[ApiController]` controllers.
- **Why:** widely known, attribute-based authorization and routing are explicit and easy to read.
- **Rejected:** Minimal APIs. Also a good option. The choice is mostly style at this size.

### D-10 int identity keys
- **Chosen:** `int` identity primary keys.
- **Why:** small, readable in URLs and logs, good clustered index behaviour.
- **Rejected:** `Guid`. Guessable ids are not a security problem here, because every endpoint checks authorization and ownership.

### D-11 Pinned tool versions
- **Chosen:** `dotnet-tools.json` local manifest (dotnet-ef 10.0.15) and `.nvmrc` (Node 26.14.0).
- **Why:** everyone (and CI) uses the same versions. Run `dotnet tool restore` and `nvm use`.
