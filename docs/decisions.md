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
| D-12 | 1 (review) | Reschedule shares the booking code; may change staff member |
| D-13 | 1 (review) | A customer cannot have two overlapping appointments |
| D-14 | 1 (review) | Half-open intervals; cancelled appointments are ignored |
| D-15 | 1 (review) | Others' appointments return 404, ownership from the token |
| D-16 | 1 (review) | No role on registration; first admin seeded from configuration |
| D-17 | 1 (review) | Bookings must be in the future, inside working hours and on the slot grid |
| D-18 | 1 (review) | Duration and price snapshot on the appointment |
| D-19 | 2 | Built-in OpenAPI document + Swagger UI only |
| D-20 | 2 | Database rules also enforced with check constraints |
| D-21 | 2 | One throw-away database per integration test run |
| D-22 | 2 | No HTTPS redirection inside the API |
| D-23 | 3 | JWT details: HS256, 60 minutes, no refresh token |
| D-24 | 3 | Login rate limit: built-in fixed window per IP |
| D-25 | 3 | Same login error for every failure (no user enumeration) |
| D-26 | 3 | Secure by default: fallback authorization policy |
| D-27 | 3 | Expected errors as exceptions, mapped centrally to ProblemDetails |
| D-28 | 3 | Settings validated at startup; secrets random per test run |
| D-29 | 4 | Turkish_CI_AS on every text column (Turkish I/ı rules) |
| D-30 | 4 | Soft delete for services and staff; deactivating staff also blocks login |
| D-31 | 4 | Working hours: one shift per day, whole week replaced at once |
| D-32 | 4 | Staff accounts only through the admin endpoint |
| D-33 | 4 | Public staff data without contact details; 403 for another staff member's schedule |
| D-34 | 4 | Enums as names in JSON |
| D-35 | 5 | Staff with upcoming appointments cannot be deactivated; services can (completes D-30) |
| D-36 | 5 | Working-hours change refused if appointments would fall outside (completes D-31) |
| D-37 | 5 | Deadlock / lock timeout → 503 + Retry-After, no automatic retry |
| D-38 | 5 | Concurrency is proven by tests that fail without the lock |
| D-39 | 5 | Business time zone and slot grid from configuration |
| D-40 | 6 | JWT in sessionStorage |
| D-41 | 6 | Vite dev proxy instead of CORS |
| D-42 | 6 | `GET /api/business` tells the UI the time zone |
| D-43 | 6 | Frontend: react-router only, fetch, plain CSS, error texts translated in the UI |
| D-44 | 6 | Availability returns the shift and can exclude the caller's own appointment |
| D-45 | 6 | Admin-only `GET /api/staff/{id}/details` with contact data |
| D-46 | 6 | Staff and admin UI: role menus, one shared schedule page |
| D-47 | 6 | Saving a staff member's services keeps assignments to inactive services |
| D-48 | 7 | Compose: the API applies migrations on startup |
| D-49 | 7 | nginx as the single entry point; forwarded headers only from that proxy |
| D-50 | 7 | CI: three jobs; Docker is validated only in CI; SQL password generated per run |
| D-51 | 7 | `GET /api/health` with a database check, built-in health checks |
| D-52 | 8 | Notifications are queued after the commit and sent in the background |
| D-53 | 8 | Mock WhatsApp sender only; a real one must use the official Cloud API |
| D-54 | 8 | Notification contents, recipient and phone masking |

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
- **Chosen:** in a transaction, lock the customer's `Users` row and then the target `Staff` row with
  `WITH (UPDLOCK, ROWLOCK)`, then check overlap, then insert. Same for reschedule.
  The fixed lock order (customer → staff) prevents deadlock cycles (see D-13).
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

### D-12 Reschedule shares the booking code; may change staff member
- **Chosen:** create and reschedule call the same validation + lock + overlap check. Reschedule accepts
  an optional `staffId`. The lock is taken on the **target** staff member; the moved appointment is
  excluded from the overlap check.
- **Why:** one code path means one place to get the concurrency right. Only the calendar that
  *receives* the appointment can get a double booking; freeing the old slot is always safe.
- **Rejected:** locking both old and new staff rows (unnecessary, and two locks would need ordering).
  Forbidding staff changes (the customer would have to cancel and book again, and could lose the slot in between).

### D-13 A customer cannot have two overlapping appointments
- **Chosen:** reject with 409 if the customer already has a scheduled appointment that overlaps,
  with any staff member. The customer row is locked before the staff row, so this also holds
  for parallel requests.
- **Why:** one person cannot be in two chairs at once; allowing it would let one customer block
  several staff members.
- **Rejected:** an application-level check without a lock (two browser tabs could still race).
  Allowing it (simpler, but unrealistic for a salon or clinic).

### D-14 Half-open intervals; cancelled appointments are ignored
- **Chosen:** `[start, end)` with the test `a.Start < b.End && b.Start < a.End`, and only
  `Status = Scheduled` rows take part.
- **Why:** with half-open intervals back-to-back appointments (`10:00–10:30`, `10:30–11:00`) do not
  overlap, without "minus one minute" tricks. Cancelled rows stay for history but free their slot.
- **Rejected:** closed intervals `[start, end]` (back-to-back would conflict). Deleting cancelled rows (history is lost).

### D-15 Others' appointments return 404, ownership from the token
- **Chosen:** queries are filtered with the user id from the JWT. A row that does not belong to the
  caller is treated as not found (404).
- **Why:** the client cannot fake ownership by sending another id, and a 404 does not reveal that the id exists.
- **Rejected:** 403 (reveals existence). Trusting a `customerId` in the request body for customers.
- **Tested:** integration tests with two customers (list, get, cancel, reschedule).

### D-16 No role on registration; first admin seeded from configuration
- **Chosen:** the register request type has no `Role` property; the server sets `Customer`.
  On startup, if no admin exists and `SeedAdmin:Email` / `SeedAdmin:Password` are configured
  (user-secrets or environment variables), that admin is created.
- **Why:** binding only the fields we declare prevents mass assignment. The admin password never
  touches the repository and the seed is idempotent (runs only when no admin exists).
- **Rejected:** a hard-coded default admin (`admin/admin123`) in a migration (public repo = public password).
  A "first registered user becomes admin" rule (anyone who finds a fresh deployment first wins).
  A separate CLI command (one more thing to explain and run).

### D-17 Bookings must be in the future, inside working hours and on the slot grid
- **Chosen:** reject (400) when the start is not after "now", when `[start, end)` is not fully inside
  that day's shift, or when the start is not shift start + n × `SlotIntervalMinutes`.
- **Why:** the API must enforce the rules itself; the UI only shows valid slots, but anyone can call
  the API directly. The grid keeps calendars tidy (no 10:07 bookings).
- **Rejected:** validating only in the frontend.

### D-18 Duration and price snapshot on the appointment
- **Chosen:** `Appointments.EndUtc` and `Appointments.Price` are copied from the service at booking time.
  Reschedule keeps the original duration and price.
- **Why:** an appointment is an agreement made at a certain moment; later changes to the service must
  not silently move its end time or change what the customer pays.
- **Rejected:** always reading duration and price from `Services` (old appointments would change).
  Service versioning tables (more complex than needed).

### D-19 Built-in OpenAPI document + Swagger UI only
- **Chosen:** `Microsoft.AspNetCore.OpenApi` (part of the .NET 10 template) generates `/openapi/v1.json`;
  `Swashbuckle.AspNetCore.SwaggerUI` only renders it at `/swagger`. Development environment only.
- **Why:** Microsoft's own generator is the default since .NET 9. The UI package is small and adds no generator.
- **Rejected:** full Swashbuckle (a second generator doing the same job). Scalar UI (fine, but the
  project brief asks for Swagger).

### D-20 Database rules also enforced with check constraints
- **Chosen:** check constraints for role and status values, service duration (> 0, multiple of 5),
  prices (>= 0), `EndTime > StartTime`, `EndUtc > StartUtc`; unique indexes for email, service name,
  one shift per day and one staff profile per user.
- **Why:** the API validates first and returns friendly 400 errors, but the database is the last line
  of defence against bugs, manual SQL and future code paths.
- **Rejected:** validation only in C# (any other writer could store invalid data).

### D-21 One throw-away database per integration test run
- **Chosen:** `ApiFactory` creates `AppointmentSystem_Tests_<guid>`, applies the migrations, and drops it
  at the end. The server comes from `TEST_SQLSERVER`, defaulting to the local instance with Windows auth.
  The test connection string is added last to configuration, so it overrides user-secrets.
- **Why:** tests never touch the development database, and tests also prove that the migrations work.
  A test asserts the database name so a misconfiguration fails loudly.
- **Rejected:** `EnsureCreated` (skips migrations, so they would not be tested). A shared, permanent test database
  (left-over data between runs). Resetting tables between tests with Respawn (not needed yet; tests use unique data).

### D-22 No HTTPS redirection inside the API
- **Chosen:** the template's `UseHttpsRedirection` was removed.
- **Why:** in the Docker setup TLS is terminated in front of the API (reverse proxy / hosting platform);
  redirecting inside the container only causes warnings and redirect loops. Locally the `https` launch profile is still available.
- **Rejected:** keeping it (warnings in tests and containers without an HTTPS port).

### D-23 JWT details: HS256, 60 minutes, no refresh token
- **Chosen:** symmetric HMAC-SHA256 key (`Jwt:SigningKey`, at least 32 characters) from user-secrets / environment.
  Claims `sub`, `email`, `name`, `role`. `MapInboundClaims = false` so claim names stay as in the token.
  Lifetime 60 minutes, clock skew 30 seconds (default would be 5 minutes). Only HS256 is accepted.
- **Why:** one API both issues and validates tokens, so one shared secret is enough and easy to explain.
- **Rejected:** RS256 key pair (useful when *other* services validate tokens without being able to issue them).
  Refresh tokens (need storage, rotation and revocation; out of scope, the user logs in again).
  Cookie authentication (would also need CSRF protection; how the SPA stores the token is decided in stage 6).

### D-24 Login rate limit: built-in fixed window per IP
- **Chosen:** `Microsoft.AspNetCore.RateLimiting`, policy `login`, 5 requests / 60 s per client IP, no queue,
  429 with `Retry-After`. Only on `POST /api/auth/login`. Limits come from configuration.
- **Why:** slows down password guessing with no extra package and a few lines of code.
- **Rejected:** account lockout after N failures (an attacker could lock a real user out on purpose).
  CAPTCHA (third-party dependency, worse UX). Sliding window / token bucket (smoother, but harder to explain;
  fixed window is enough here). Redis-backed distributed limiter (only one API instance).
- **Known limitations:** counters are per instance and reset on restart; users behind the same NAT share a quota;
  behind a proxy the forwarded-headers middleware is needed to see the real IP (done in stage 7, D-49).

### D-25 Same login error for every failure (no user enumeration)
- **Chosen:** unknown email, wrong password and inactive account all return 401 "Invalid email or password.";
  for an unknown email a dummy password hash is verified anyway, so timing is similar.
- **Why:** an attacker should not learn which emails have accounts.
- **Trade-off:** registration still answers 409 for a taken email. Hiding that would need an email-confirmation
  flow, which is out of scope.

### D-26 Secure by default: fallback authorization policy
- **Chosen:** `SetFallbackPolicy(RequireAuthenticatedUser)`. Public endpoints must say `[AllowAnonymous]`.
- **Why:** a forgotten `[Authorize]` would otherwise silently publish an endpoint. Now the mistake is the safe one.
- **Side effect:** an anonymous request to an unknown URL gets 401 instead of 404 (the policy also applies when no
  endpoint matches). This is acceptable and does not reveal which routes exist. Swagger UI is served by
  middleware before authorization, and the OpenAPI document is explicitly anonymous.

### D-27 Expected errors as exceptions, mapped centrally to ProblemDetails
- **Chosen:** `ConflictException`, `NotFoundException`, `BusinessRuleException` thrown by services and converted by
  one `IExceptionHandler`. Login returns `null` instead of throwing, because a failed login is a normal outcome.
- **Why:** controllers stay short and every error has the same ProblemDetails shape.
- **Rejected:** a `Result<T>` type returned from every service method (explicit, but adds a lot of boilerplate
  for a small project). Returning `IActionResult` from services (mixes HTTP into business code).

### D-28 Settings validated at startup; secrets random per test run
- **Chosen:** `ValidateDataAnnotations().ValidateOnStart()` for JWT and rate-limit settings. Integration tests generate
  a random signing key and admin password for each run, and role checks use a controller that exists only in the
  test assembly.
- **Why:** a missing secret fails immediately with a clear message, not at the first login in production.
  Nothing secret, not even a test key, is committed.
- **Rejected:** a fixed test key in `appsettings.Development.json` (easy to copy into production by mistake).

### D-29 Turkish_CI_AS on every text column (Turkish I/ı rules)
- **Context:** during stage 4 a test showed that "SERVICE" and "service" were accepted as two different
  service names. The development server's default collation is `Turkish_CI_AS`, where the lower case of
  `I` is `ı` (dotless) and the upper case of `i` is `İ` (dotted). So "SERVICE" lower-cased is "servıce",
  not "service". Meanwhile the SQL Server container used in CI defaults to `SQL_Latin1_General_CP1_CI_AS`,
  where the opposite happens ("SAÇ KESİMİ" ≠ "saç kesimi"). The same code behaved differently per machine.

  | Comparison | Turkish_CI_AS | Latin1 (CI default) |
  |---|---|---|
  | `service` = `SERVICE` | different | equal |
  | `saç kesimi` = `SAÇ KESİMİ` | equal | different |
  | `kırpık` = `KIRPIK` | equal | different |

- **Chosen:** `Turkish_CI_AS` for every `string` property via a model convention
  (`configurationBuilder.Properties<string>().UseCollation(...)`), applied by migration `UseTurkishCollation`.
  The target users are Turkish salons and clinics, so names are Turkish text.
- **Why per column and not only the database default:** `ALTER DATABASE ... COLLATE` changes only the default for
  *new* columns; existing columns keep their collation. It also needs exclusive access to the database.
  Column collation also wins over the database default in comparisons, so behaviour no longer depends on the server.
  EF drops and recreates the unique indexes on `Users.Email` and `Services.Name` around the column change.
- **Verified:** integration tests create their database with a Latin1 default on purpose and assert that every
  text column is `Turkish_CI_AS`; Turkish duplicates (`SAÇ KESİMİ` / `saç kesimi`, `KIRPIK` / `kırpık`) are rejected.
- **Emails:** normalised with `ToLowerInvariant()` before storing and comparing, so the result does not depend on
  the server's or the thread's culture (`"I".ToLower()` is `"ı"` under tr-TR, `ToLowerInvariant()` gives `"i"`).
  Covered by a unit test running under tr-TR and an integration test registering `ILKER.Ilgaz@Example.COM`.
- **Rejected:** `Latin1_General_100_CI_AS` (wrong for Turkish names). Leaving it to the server (environment-dependent).
  Comparing with `ToLower()` in C# (culture-dependent, and prevents index use).

### D-30 Soft delete for services and staff; deactivating staff also blocks login
- **Chosen:** `DELETE` sets `IsActive = false` (204, idempotent). Inactive services/staff are hidden from public lists,
  return 404 to non-admins, cannot be assigned or booked. Admins see them with `includeInactive=true` and reactivate with `PUT`.
  Deactivating a staff member also deactivates their user account, so they cannot log in.
- **Why:** appointments reference services and staff (FKs with `Restrict`); deleting would break history.
  A staff member who left should not keep access.
- **Rejected:** hard delete (breaks history or needs cascading deletes). A separate "archived" table (more code, same effect).
  Keeping the login active for inactive staff (simpler rule "one flag = everything off" is easier to explain).
- **Not handled yet:** what happens to *future* appointments of a deactivated staff member or service. They stay as they are;
  the admin decides (cancel or reschedule) once appointment endpoints exist.

### D-31 Working hours: one shift per day, whole week replaced at once
- **Chosen:** `PUT /api/staff/{id}/working-hours` replaces the whole week in one transaction
  (`ExecuteDelete` + insert). Two entries for the same day are rejected with 400 before touching the database;
  the unique index `(StaffId, DayOfWeek)` is the last line of defence (a race becomes 409).
  Times must be in 5-minute steps and `end > start` (also a check constraint).
- **Why:** the schedule is edited as one form in the UI; replacing it as a whole avoids per-day create/update/delete endpoints.
  With one shift per day, "overlapping hours on the same day" cannot be stored at all.
- **Rejected:** several shifts per day (breaks, split shifts): needs real interval-overlap validation; out of scope for now.
  Per-day `POST`/`DELETE` endpoints (more endpoints, partial states).
- **Not handled:** changing the hours does not touch existing appointments outside the new hours.

### D-32 Staff accounts only through the admin endpoint
- **Chosen:** `POST /api/staff` (admin only) creates the user with role Staff and the staff profile in one `SaveChanges`.
  There is no other way to obtain the Staff role (registration always creates customers, D-16).
- **Why:** one transaction means there is never a staff login without a staff profile or the other way round.
- **Rejected:** "promote a customer to staff" endpoint (mixes customer history with staff data; not needed).
  Invitation e-mail with a password-reset link (needs e-mail sending; the admin sets an initial password instead).

### D-33 Public staff data without contact details; 403 for another staff member's schedule
- **Chosen:** anonymous staff endpoints return name, title and services only. A staff member editing another staff
  member's working hours gets **403** (not 404).
- **Why:** customers need to choose a staff member, not contact them privately. Staff profiles are public anyway,
  so a 403 does not reveal anything; 404 is used where existence itself is private (appointments, D-15).

### D-34 Enums as names in JSON
- **Chosen:** `JsonStringEnumConverter` globally: `"Monday"`, `"Scheduled"` instead of `1`, `1`. Numbers are still accepted.
- **Why:** readable in Swagger and in the frontend, and not tied to the numeric values.
  (`DayOfWeek` numbers start at Sunday = 0, which is a classic source of bugs.)

### D-35 Staff with upcoming appointments cannot be deactivated; services can (completes D-30)
- **Chosen (by the product owner, stage 5):**
  - Staff: `DELETE` / `PUT isActive=false` returns **409** with the number of scheduled appointments that have
    not ended yet. The admin cancels or reschedules them first.
  - Service: deactivation is always allowed. No new bookings, but existing appointments still happen, because
    their duration and price are stored on the appointment (D-18).
- **Concurrency:** the check and the change run in one transaction holding the **same staff row lock as booking**.
  Without it, a booking could be inserted between "no appointments found" and "IsActive = false".
- **Rejected:** deactivate and auto-cancel (the customer loses an appointment without asking; also needs
  notifications). Deactivate and leave appointments (an inactive staff member who cannot log in would still have
  appointments). Blocking service deactivation too (stricter than needed; the service is still delivered as agreed).

### D-36 Working-hours change refused if appointments would fall outside (completes D-31)
- **Chosen (by the product owner, stage 5):** `PUT /api/staff/{id}/working-hours` returns **409** if any scheduled
  appointment that has not ended would no longer fit completely inside the new schedule; the response lists up to 10
  of them (`#id yyyy-MM-dd HH:mm`). The old schedule stays unchanged.
- **Concurrency:** same staff row lock as booking, so a booking cannot be added between the check and the save.
- Existing appointments are only checked for "inside the hours", not for the slot grid: moving the shift start from
  09:00 to 09:10 does not invalidate a 09:30 appointment.
- **Rejected:** allow and warn (inconsistent data). Allow and auto-cancel (too harsh for customers).

### D-37 Deadlock / lock timeout → 503 + Retry-After, no automatic retry
- **What can happen:** a request waits for a row lock longer than the command timeout (SqlClient error -2),
  waits longer than a `LOCK_TIMEOUT` (1222), or SQL Server picks it as a deadlock victim (1205). In all three cases the
  statement or transaction was rolled back and nothing was saved.
- **Chosen:** `AppExceptionHandler` maps these errors (searching the exception chain, because EF wraps them) to
  **503** with `Retry-After: 1` and a ProblemDetails body, and logs a warning. All other unexpected errors stay 500.
- **Why 503:** it is a temporary server-side condition, not a client error (4xx) and not a bug (500). The client
  can safely retry.
- **Rejected:** EF's `EnableRetryOnFailure` (would require wrapping every explicit transaction in an execution strategy;
  more code to explain, and retrying a booking silently could hide real contention). 409 (would tell the user the slot
  is taken, which may not be true).
- **Deadlock prevention:** fixed lock order customer → staff for bookings; admin operations lock only the staff row.
  No code path locks staff and then a user, so no cycle is possible between our transactions.
- **Tested:** `LockTimeoutTests` holds the staff lock from a separate connection while the API (2 s command timeout)
  tries to book → 503 + `Retry-After`; after the lock is released the same booking succeeds.
  A deadlock is not reproduced in tests because our lock order prevents it.

### D-38 Concurrency is proven by tests that fail without the lock
- **Chosen:** parallel HTTP requests released together from a gate (`TaskCompletionSource`), against real SQL Server,
  asserting both status codes and the final database state. Race tests with admin operations run 16 rounds and start
  the admin request 0–7.5 ms later in each round (busy wait, because `Task.Delay` has ~15 ms resolution on Windows).
- **Why the delay:** without it the admin request (less work before the lock) always won, so the race never really
  happened and the test would have passed even without the lock. With the delay, both orders occur.
- **Verified (stage 5):** with `WITH (UPDLOCK, ROWLOCK)` temporarily removed, all six concurrency tests failed
  (for example 12 of 25 parallel bookings for the same slot succeeded; an inactive staff member kept 6 appointments).
  With the lock restored, the concurrency tests passed 5 runs in a row.
- **Limitation:** a passing race test is evidence, not proof; timing differs per machine. The tests that check the
  invariant ("never inactive staff with appointments") are written so they can only fail, never pass by luck in the wrong direction.

### D-39 Business time zone and slot grid from configuration
- **Chosen:** `Business:TimeZone` (default `Europe/Istanbul`) and `Business:SlotIntervalMinutes` (default 15), validated at
  startup (known time zone id, multiple of 5). Slot and time-rule logic is a pure static class (`SlotCalculator`) with
  unit tests; the API converts with `TimeZoneInfo` and returns `DateTimeOffset` values with the local offset.
- **Rejected:** hard-coded +03:00 (wrong as soon as a business in another zone, or a zone with daylight saving, uses it).

### D-40 JWT in sessionStorage
- **Chosen (by the product owner, stage 6):** the token, its expiry and the user are stored in `sessionStorage`.
  A page reload keeps the session; closing the tab or browser ends it (good on shared devices). The UI also logs out
  when `expiresAt` is reached and when the API answers 401 to a request that carried a token.
- **Risk:** any script running on the page can read it (XSS). Mitigations: React escapes all text, the UI never sets
  raw HTML and loads no third-party scripts; the token lives 60 minutes (D-23).
- **Rejected:** `localStorage` (survives closing the browser, same XSS exposure). Memory only (session lost on every
  reload; would need refresh tokens). httpOnly cookie (best against XSS, but needs cookie authentication, SameSite and
  CSRF protection in the API; reworks stage 3 for a portfolio project).

### D-41 Vite dev proxy instead of CORS
- **Chosen (by the product owner, stage 6):** the browser only talks to `http://localhost:5173`; Vite forwards
  `/api/*` to the API (`API_URL`, default `http://localhost:5236`). The UI uses relative URLs (`/api/...`).
- **Why:** same origin, so the API needs no CORS policy, and the production setup (stage 7: one origin, reverse proxy)
  looks the same.
- **Note:** behind the proxy the API sees every request from 127.0.0.1, so the login rate limit (per IP, D-24) is shared
  by all local users. Fine in development. In Docker nginx forwards the client IP (D-49).
- **Rejected:** CORS in the API (extra configuration that only development needs).

### D-42 `GET /api/business` tells the UI the time zone
- **Chosen (by the product owner, stage 6):** anonymous endpoint returning `{ timeZone, slotIntervalMinutes }`. The UI
  formats every time with `Intl.DateTimeFormat(..., { timeZone })` and computes "today" in that zone, so a visitor
  whose computer is in another zone still sees the business's times.
- `timeZone` is converted to an IANA id (`BusinessCalendar.IanaTimeZoneId`): the setting may be a Windows id such as
  "Turkey Standard Time", which browsers do not understand. The availability response uses the same id.
- **Rejected:** a `VITE_BUSINESS_TIME_ZONE` setting in the UI (the same setting in two places can drift apart).

### D-43 Frontend: react-router only, fetch, plain CSS, error texts translated in the UI
- **Dependencies (product owner's choice):** `react-router` for real URLs (back button, reload, deep links, return to the
  booking after login). Nothing else at runtime. The Vite template's dev tools (TypeScript, oxlint) stay.
- **Data loading:** a small `useLoad` hook (load when a key changes, cancel the previous request, reload). TanStack
  Query was rejected as more than this app needs.
- **Booking state in the URL** (`?service=&staff=&date=&start=`): a reload or the detour through login/registration keeps
  the selections. The `next` parameter after login only accepts paths inside the app (no open redirect).
- **Errors:** the API keeps English ProblemDetails. `api/messages.ts` maps known titles to Turkish and falls back to one
  message per status: 409 (slot taken: the slot list reloads), 429 (uses `Retry-After`), 503, 502/network
  ("Sunucuya ulaşılamadı"). Matching English titles couples the UI to the API texts; machine-readable error codes in
  ProblemDetails would remove that and can be added later if needed.
- **Styling:** one CSS file, mobile first, 44 px touch targets, no UI kit.

### D-44 Availability returns the shift and can exclude the caller's own appointment
- **Problem 1:** an empty slot list meant either "day off" or "fully booked"; the UI could not tell which.
  **Chosen:** the response has `shift` (`{ start, end }` or `null`), the UI shows two different messages.
- **Problem 2:** while rescheduling, the appointment being moved counted as busy, so 10:00 → 10:15 (45-minute service)
  was not offered although the API's reschedule allows it (the API already ignores the appointment itself).
  **Chosen:** optional `excludeAppointmentId`. It is honoured only for a signed-in caller who may see that appointment
  (`AppointmentService.IsVisibleAsync`, the same rule as `GET /api/appointments/{id}`); otherwise it is ignored
  without an error, so the parameter cannot be used to find out about other people's appointments.
- Proven by an integration test that fails when the exclusion is removed.
- **Rejected:** computing the free slots in the browser from the appointment list (customers cannot see other
  customers' appointments; the rules would exist twice); a separate "reschedule availability" endpoint (same logic twice).

### D-45 Admin-only `GET /api/staff/{id}/details` with contact data
- `PUT /api/staff/{id}` replaces all fields, including the phone number, but the public `GET /api/staff/{id}` does not
  return the phone or the email (personal data). Editing from the UI would have wiped the phone number.
- **Chosen:** a separate admin-only endpoint that adds `email` and `phoneNumber`. The public response stays as it is.
- **Rejected:** adding the phone to the public response (leaks personal data); a PATCH endpoint (more code and rules
  for one form).

### D-46 Staff and admin UI: role menus, one shared schedule page
- The menu and the start page depend on the role; staff and admins land on `/schedule`. `RequireAuth roles` only hides
  pages, the API still decides.
- One `SchedulePage` for both roles: the API already filters by the token (staff see their own appointments), admins
  get a staff filter (`?staff=`) and "show past" (`?past=1`) in the URL.
- Staff can cancel but not reschedule from the UI (reschedule is a customer/admin flow; the customer chooses the new
  time). Admins can do both and can open a staff member's appointments when deactivation is refused (409, D-35).
- Error details from the API (`upcomingAppointments` lists) are turned into Turkish sentences with the count and the
  first appointments, e.g. why the working hours were not saved.
- **Rejected:** separate pages per role with copied list code; a calendar grid view (more code, hard on mobile; a
  day-grouped list is enough for now).

### D-47 Saving a staff member's services keeps assignments to inactive services
- **Bug found in review:** a staff member offered service X; X was deactivated; the admin pressed "Hizmetleri kaydet"
  without changes; after X was reactivated the staff member no longer offered it.
- **Root cause:** `PUT /api/staff/{id}/services` replaced the whole set, but every response (and the UI's service
  list) contains only active services. A client therefore could never send X back, and the replace deleted it.
  The deactivation itself did not lose anything; the full-replace rule did, on the next save.
- **Chosen:** the endpoint replaces only the set of active services; assignments to inactive services are left as
  they are. The admin details response lists them as `inactiveServices`, and the UI shows them as disabled,
  checked boxes with a note. Covered by two integration tests (the first fails with the old rule).
- **Rejected:** fixing only the UI by sending inactive ids back (any other client, e.g. Swagger, would still lose
  data); deleting assignments when a service is deactivated (reactivation would need a manual re-assignment for
  every staff member).

### D-48 Compose: the API applies migrations on startup
- **Chosen (by the product owner, stage 7):** `Database:MigrateOnStartup=true` makes the API call
  `Database.MigrateAsync()` before seeding the admin. Only `docker-compose.yml` sets it; in development migrations
  stay a manual `dotnet ef database update`, so a schema change is never applied by accident.
- **Why:** one container, a few lines of code, and `docker compose up` gives a working system on an empty volume.
- **Rejected:** a separate migration container with `dotnet ef migrations bundle` (closer to production practice,
  but a second image and start-order rules); applying migrations by hand after `compose up` (easy to forget).
- **Limitation:** several API instances starting at once could race on the migration. This setup has one instance;
  with more, migrations should become a separate deployment step.

### D-49 nginx as the single entry point; forwarded headers only from that proxy
- **Chosen (by the product owner, stage 7):** the web image is nginx serving the Vite build and forwarding `/api/`
  to the API, the same single-origin setup as the Vite proxy in development (D-41). Only nginx publishes a port.
- **Client IP:** nginx sets `X-Forwarded-For $remote_addr` (overwrite, not append) and `X-Forwarded-Proto`. The API
  runs `UseForwardedHeaders` first in the pipeline with `ForwardLimit = 1` and trusts exactly the addresses in
  `ReverseProxy:KnownProxies`; the framework's default trust of loopback is removed. Compose gives nginx a fixed
  address (`172.30.0.10`) and passes it to the API.
- **Why:** without it every login would come from nginx's address and all users would share one rate-limit quota;
  trusting the header from anyone would let an attacker pick a new IP per request and never be limited.
- **Tested:** `ForwardedHeadersTests` (in-memory server with a simulated peer address): the trusted proxy's header
  is used, any other sender's is ignored, only the last hop counts, each client behind the proxy has its own limit,
  a fake header from a direct client does not reset the limit. Without `UseForwardedHeaders` three of the five
  tests fail; when every sender is trusted three fail. The CI smoke test repeats the fake-header check through real nginx.
- **Rejected:** trusting the whole Compose subnet (the Docker gateway address of published ports is in that subnet);
  the API serving the static files itself (no proxy, so the setup could not be checked in Compose).

### D-50 CI: three jobs; Docker is validated only in CI; SQL password generated per run
- **Jobs:** backend (build, unit tests, integration tests against SQL Server 2022 in a container), web (`npm ci`,
  lint, type check + build), docker (build both images, `compose up --wait`, smoke test through nginx: health,
  pages, time zone data, migrations + admin login, rate limit with a forged `X-Forwarded-For`).
- **Password (product owner's choice):** generated with `openssl rand` in each run and masked with `::add-mask::`;
  the Docker job writes a `.env` the same way. Nothing in the repository, no GitHub secret to set up, and pull
  requests from forks work too. SQL Server is started with `docker run` rather than as a service container,
  because service containers are created before any step can generate the password.
- **Why only in CI:** Docker cannot run on the development machine (virtualisation is off, D-01). The workflow is
  the only place where the images and the Compose file are actually executed.
- **Rejected:** a fixed password in the workflow file (public repository); a repository secret (fork PRs would fail).

### D-51 `GET /api/health` with a database check, built-in health checks
- **Chosen:** `AddHealthChecks()` with a small `DatabaseHealthCheck` (`CanConnectAsync`), mapped at `/api/health`
  (under `/api` so it is reachable through nginx), anonymous. Returns `Healthy` / `Unhealthy` (503).
- **Why:** one request proves the whole chain nginx → API → SQL Server; no extra NuGet package.
- **Not done:** no Docker `HEALTHCHECK` for the API container, because the ASP.NET runtime image has no curl/wget;
  CI polls the endpoint instead. Installing curl only for that was rejected (bigger image, more to patch).

### D-52 Notifications are queued after the commit and sent in the background
- **Chosen (by the product owner, stage 8):** after `CommitAsync` (which releases the customer and staff row locks)
  `AppointmentService` calls `AppointmentNotifier`. It reads the customer's phone number and writes a message to a
  bounded in-memory `Channel` (1000 messages). `NotificationDispatcher`, a `BackgroundService`, sends them one at a
  time with a 10 s timeout and logs failures.
- **Why:** sending inside the transaction would hold the locks during a network call (every other booking for that
  staff member waits) and could announce an appointment that is then rolled back. Sending inline after the commit
  is correct but makes the user wait for WhatsApp. The queue keeps the response fast and isolates failures.
- **Guarantees, each tested:** the sender sees the committed row and can take both row locks (test fails when the
  message is queued before the commit); a throwing sender does not change the 201/200 and the next message still
  goes out; a customer without a phone number books, reschedules and cancels normally; the response arrives while
  the sender is still blocked. `AppointmentNotifier` throws if it is ever called inside a transaction.
- **Rejected:** a transactional outbox table (no lost messages, retries; but a new table, migration and polling
  worker: more than a mock needs); sending inline after the commit (slow sender = slow booking).
- **Limitations:** messages in the queue are lost when the API stops; no retry; one API instance only. If messages
  become important (reminders, payments), the outbox is the next step.

### D-53 Mock WhatsApp sender only; a real one must use the official Cloud API
- **Chosen:** `INotificationSender` with one implementation, `LoggingNotificationSender`, registered by default. It
  sends nothing and logs `[MOCK WhatsApp, not sent] ...`. The README says so in its own section.
- **Real sender (not built):** only the official WhatsApp Business Platform (Cloud API). Business-initiated messages
  need pre-approved templates, so the sender would map `AppointmentNotificationKind` to a template and pass the names
  and time as parameters. The token would come from user-secrets / `.env`, like the JWT key.
- **Rejected:** unofficial WhatsApp Web libraries (against WhatsApp's terms, accounts get banned); using a real
  account or key in this project (product owner's rule).

### D-54 Notification contents, recipient and phone masking
- **Recipient (product owner's choice):** the customer only, whoever made the change (customer, staff, admin).
  No phone number → no message, nothing else changes.
- **Content:** Turkish text with service, staff member and time in the business time zone; reschedule also shows
  the previous time. Month and day names are spelled out in code (`NotificationText`), so the text does not depend
  on the server's culture data.
- **Masking:** logs contain `+**********67` (last two digits); numbers shorter than 8 digits are hidden fully. The
  queue item holds the full number because the sender needs it; it is never logged. Unit tests check the mock's and
  the dispatcher's log output for the full number.
- **Note:** the logged text contains the customer's name. Acceptable for a development log; a production setup
  would log only the kind and the appointment id.

### D-55 Optional demo data, created through the application services
- **Chosen:** `DemoDataSeeder` (`Features/Demo`) runs at startup only when `Database:SeedDemoData` is `true`
  (default `false`; Compose: `SEED_DEMO_DATA`) **and** the database has no services at all. It creates 5 services,
  3 staff members with services and working hours, 3 customers and 7 appointments on the coming working days.
- **Through the real services (product owner's choice):** `ServiceCatalog`, `StaffDirectory`, `AuthService` and
  `AppointmentService.BookAsync` as an admin caller. Working hours, the slot grid, overlaps, "not in the past" and
  the row locks apply exactly as for a user. A booking a rule rejects is logged and skipped, never forced.
- **Never touches a database in use:** any existing service stops it; a second guard skips it when one of the demo
  emails is already registered. Re-running adds nothing (tested).
- **Content:** made-up names, `example.com` emails (reserved, never deliver mail), **no phone numbers** (an invented
  number could belong to a real person, and it keeps the mock WhatsApp log quiet). Appointment times are relative
  to "tomorrow" in the business time zone, so they are always in the future.
- **Rejected:** SQL scripts or EF `HasData` (would bypass the business rules and live in migrations forever); a
  separate CLI command (one more thing to learn for a portfolio demo).

### D-56 One demo password from configuration
- **Chosen (product owner's choice):** every demo account uses `DemoData:Password` (user-secrets; Compose:
  `DEMO_PASSWORD`). Missing or shorter than 8 characters → nothing is added and the API logs a warning that names
  the setting and the command to set it.
- **Rejected:** a password in code or `appsettings.json` (the repository is public); one password per account
  (more setup for no gain in a demo).

### D-57 Visual theme: own-hosted Outfit font, CSS variables, still plain CSS
- **Font:** Outfit 400/500/700/800 from the `@fontsource/outfit` package (OFL-1.1). Vite bundles the woff2 files,
  so no request goes to a font CDN (privacy, works offline / in Docker). Every weight includes the `latin-ext`
  subset, which has the Turkish letters (ğ, ı, İ, ş) and ₺.
- **Theme:** one set of CSS variables in `index.css` (purple primary `#4b32d6`, yellow accent `#ffc83d`, 28px
  radius). Contrast: white on the primary and dark text on the yellow both pass WCAG AA for normal text.
- **Shared building blocks:** `Page` (purple header, optional hero with decoration), `Avatar` (initials),
  `Status` (skeleton loaders, empty state, error and success alerts). Pages only compose them.
- **Kept:** no UI kit and no CSS framework (D-43); the redesign changes markup and CSS only, not behaviour, API
  calls or permissions.

### D-58 Animations in CSS only, switched off for reduced motion
- **Chosen:** keyframes in `index.css`: staggered rise-in of cards, hover lift, a pulse when an option is selected,
  a 6-second float for the hero decoration, pop-in + confetti for the "appointment created" message, shimmer for
  skeletons. Entrance animations use `animation-fill-mode: backwards`, so they never hold a transform that would
  fight the hover lift.
- **Reduced motion:** one `@media (prefers-reduced-motion: reduce)` block shortens every animation and transition
  to ~0, removes hover transforms and hides the confetti.
- **Accessibility:** decorations and confetti are `aria-hidden`; option buttons use `aria-pressed`; visible
  `:focus-visible` ring (yellow on purple backgrounds); touch targets at least 44px; skip link to the main content.
- **Rejected:** an animation library (framer-motion etc.): a runtime dependency for effects CSS already does.
