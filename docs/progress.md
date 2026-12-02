# Progress

| Stage | Topic | Status |
|---|---|---|
| 0 | Tool and version check | ✅ Done |
| 1 | Architecture and database design | ✅ Done |
| 2 | Backend skeleton, database, migrations | ✅ Done |
| 3 | Authentication and roles | ✅ Done |
| 4 | Services, staff, working hours | ✅ Done |
| 5 | Appointment logic, double-booking prevention, concurrency test | ✅ Done (awaiting review) |
| 6 | React frontend | ⏳ Next |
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

### Stage 1 review

Clarified and documented (decisions D-12 to D-18): reschedule uses the same lock and checks and
may change the staff member; cancelled appointments never block; half-open intervals allow
back-to-back bookings; one customer cannot hold two overlapping appointments; others'
appointments return 404; registration cannot choose a role; the first admin is seeded from
configuration; past / outside working hours / off-grid bookings are rejected; duration and
price are snapshotted on the appointment. A list of planned business-rule tests was added
to architecture.md.

## Stage 2: Backend skeleton, database, migrations

- Solution `AppointmentSystem.slnx` with `src/AppointmentSystem.Api`, `tests/AppointmentSystem.UnitTests`,
  `tests/AppointmentSystem.IntegrationTests`.
- Entities in `Domain/`, `AppDbContext` and one configuration class per entity in `Data/Configurations`.
- Migration `InitialCreate` (6 tables, check constraints, unique and filtered indexes), applied to the
  local `AppointmentSystem` database.
- Connection string in user-secrets (not in `appsettings*.json`).
- OpenAPI at `/openapi/v1.json`, Swagger UI at `/swagger`, ProblemDetails for errors.
- 13 integration tests (schema, constraints, UTC round trip, pipeline): all passing.
  The unit test project has no tests yet; the first ones come with availability logic.

### How to run

```powershell
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:AppointmentSystem" "Server=.;Database=AppointmentSystem;Trusted_Connection=True;TrustServerCertificate=True" --project src/AppointmentSystem.Api
dotnet tool run dotnet-ef database update --project src/AppointmentSystem.Api
dotnet run --project src/AppointmentSystem.Api --launch-profile http   # then open http://localhost:5236/swagger
dotnet test
```

## Stage 3: Authentication and roles

- `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/auth/me` (see [api.md](api.md)).
- JWT bearer authentication, one role claim per user, secure-by-default fallback policy.
- First admin seeded from `SeedAdmin:*` configuration; JWT key from `Jwt:SigningKey`. Neither is in the repository.
- Login rate limit (5 / minute / IP, 429 + `Retry-After`).
- Expected errors (`400/404/409`) mapped to ProblemDetails in one place.
- Swagger UI has an **Authorize** button (bearer scheme in the OpenAPI document).
- Tests: 5 unit (token contents and expiry, email normalisation) + 33 integration (registration, login,
  token validation, seeding, roles, rate limit, pipeline, schema). All passing.

### Required secrets (development)

Run once from the repository root. Replace the placeholders; the values stay in your user profile, not in the repo.

```powershell
# Random 256-bit signing key, generated and stored without being printed
$bytes = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project src/AppointmentSystem.Api

dotnet user-secrets set "SeedAdmin:Email" "<admin-email>" --project src/AppointmentSystem.Api
dotnet user-secrets set "SeedAdmin:Password" "<admin-password-min-8-chars>" --project src/AppointmentSystem.Api
```

## Stage 4: Services, staff, working hours

- Setup fix: the connection string set from the AI assistant's shell in stage 2 was stored in an isolated
  environment, not in the developer's own user profile, so `dotnet run` could not find it. Setup steps and
  troubleshooting are now in the [README](../README.md); every developer sets their own user-secrets.
- Services: list / get / create / update / deactivate (`Features/Services`).
- Staff: admin-only creation of staff accounts, update, deactivate (also blocks login), assign services,
  weekly working hours (admin, or the staff member for their own schedule) (`Features/Staff`).
- `GET /api/auth/me` now returns `staffId` for staff users.
- Migration `UseTurkishCollation`: every text column uses `Turkish_CI_AS` (D-29).
- Enums are names in JSON (D-34).
- Tests: 13 unit + 62 integration, all passing. Integration tests now create their database with a Latin1
  default collation to prove the migration sets the collation on every column.

### Try it in Swagger (in this order)

1. `POST /api/auth/login` as the seeded admin → **Authorize** with the token.
2. `POST /api/services` → create two services; note the ids. Try the same name in other case
   (`SAÇ KESİMİ` / `saç kesimi`) → 409.
3. `POST /api/staff` → create a staff member; note the `id` and the email/password you used.
4. `PUT /api/staff/{id}/services` → `{ "serviceIds": [<id1>, <id2>] }`.
5. `PUT /api/staff/{id}/working-hours` → a week of shifts; then try two entries for the same day → 400.
6. **Logout** in the Authorize dialog; `GET /api/services`, `GET /api/staff?serviceId=<id1>`,
   `GET /api/staff/{id}/working-hours` work without a token.
7. Log in as the staff member → **Authorize** → `GET /api/auth/me` shows `staffId`;
   `PUT` own working hours → 200; another staff member's → 403; `POST /api/services` → 403.
8. Log in as admin again → `DELETE /api/staff/{id}` → 204; the staff member disappears from `GET /api/staff`
   and can no longer log in; `GET /api/staff?includeInactive=true` (as admin) still shows them.
   `DELETE /api/services/{id}` works the same way.

## Stage 5: Appointments, double-booking prevention, concurrency

- `GET /api/availability`, `GET/POST /api/appointments`, `POST /api/appointments/{id}/cancel|reschedule`.
- Booking and reschedule share one code path under row locks (customer → staff); D-07, D-12, D-13.
- D-30/D-31 resolved: staff with upcoming appointments cannot be deactivated (409); working hours cannot be
  changed if appointments would fall outside (409). Both use the same staff lock as booking (D-35, D-36).
- Deadlock / lock timeout → 503 + `Retry-After` (D-37).
- `Business:TimeZone` and `Business:SlotIntervalMinutes` settings (D-39).
- Tests: 30 unit + 93 integration, all passing. Concurrency tests passed 5 runs in a row; with the lock hints
  temporarily removed all 6 concurrency tests failed (D-38).

### Try it in Swagger (in this order)

Prerequisite from stage 4: a service, a staff member offering it, and working hours.

1. As a customer (`POST /api/auth/register`, then login → **Authorize**):
   `GET /api/availability?staffId=..&serviceId=..&date=YYYY-MM-DD` → pick a slot's `start`.
2. `POST /api/appointments` with `{ "staffId": .., "serviceId": .., "start": "<slot start>" }` → 201.
   Send it again → 409. Try `start` 7 minutes later → 400 (off grid).
3. `GET /api/availability` again → the slot and overlapping ones are gone.
4. `POST /api/appointments/{id}/reschedule` with a new `start` → 200; `POST .../cancel` → 200; cancel again → 409.
5. Register a second customer, **Authorize** with their token: `GET /api/appointments/{id}` of the first customer → 404.
6. As admin: book for a customer (`customerId` required), then try `DELETE /api/staff/{id}` → 409;
   `PUT /api/staff/{id}/working-hours` that excludes the appointment → 409 with the list.
