# Progress

| Stage | Topic | Status |
|---|---|---|
| 0 | Tool and version check | ✅ Done |
| 1 | Architecture and database design | ✅ Done |
| 2 | Backend skeleton, database, migrations | ✅ Done |
| 3 | Authentication and roles | ✅ Done |
| 4 | Services, staff, working hours | ✅ Done |
| 5 | Appointment logic, double-booking prevention, concurrency test | ✅ Done |
| 6 | React frontend | ✅ Done |
| 7 | Docker Compose, GitHub Actions, README | ✅ Done (CI green, including the Docker job) |
| 8 | WhatsApp notification (interface + mock sender) | ✅ Done |
| 9 | UI redesign, optional demo data | ✅ Done (awaiting review) |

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

## Stage 6a: Web app, customer flow

- `web/`: React 19 + TypeScript + Vite 8, `react-router` as the only extra dependency (D-43).
- Pages: booking (service → staff → date and slot → confirm), register, login, my appointments (cancel with a confirm
  step), reschedule (new time, optionally another staff member). Turkish UI, mobile first.
- Loading, empty and error states on every list; Turkish messages for 401, 409 (slot list reloads), 429 (with
  `Retry-After`), 503 and "API not reachable".
- Token in `sessionStorage` (D-40); Vite proxy instead of CORS (D-41).
- API: `GET /api/business` returns the IANA time zone and slot interval (D-42), with an integration test.
- Checks: `npm run build` (type check) and `npm run lint` clean; 30 unit + 94 integration tests pass.
  The flow was tried in a browser (mobile 375 px and desktop) against a throw-away database: registration with
  field errors, booking, 409 when another customer took the slot first, reschedule to another staff member, cancel,
  401 with an invalid token, 429 after repeated wrong passwords, API stopped. No automated UI tests yet.

### Try it

1. Start the API (`dotnet run --project src/AppointmentSystem.Api --launch-profile http`) and make sure there is a
   service and a staff member with working hours (stage 4 steps in Swagger).
2. In a second terminal: `cd web`, `npm install`, `npm run dev`, open <http://localhost:5173>.
3. Choose a service, a staff member, a day and a time → "giriş yapın / kayıt olun" → register → you are back at the
   confirmation with your selections → "Randevuyu onayla".
4. "Randevularım": "Ertele" (pick another time or staff member), "İptal et" → "Evet, iptal et".
5. 409: choose a slot, book the same slot in Swagger as another customer, then press "Randevuyu onayla".
6. 429: log out, enter a wrong password 6 times.

## Stage 6a fixes and 6b: staff and admin screens

6a fixes:
- The slot list tells "Personel bu gün çalışmıyor" (day off) apart from "Bu gün için boş saat kalmadı" (full) and
  shows the working hours of the day. API: availability returns `shift` (D-44).
- Reschedule offers times that overlap the appointment itself (10:00 → 10:15 for a 45-minute service); the current
  time is shown disabled. API: `excludeAppointmentId`, honoured only for callers who can see the appointment (D-44).
- Less space above the heading of the login and register boxes.

6b:
- Staff: "Randevularım" (`/schedule`, upcoming grouped by day, past/cancelled on request, cancel) and
  "Çalışma saatlerim" (`/my-hours`).
- Admin: "Randevular" (all or one staff member, cancel, reschedule), "Hizmetler" (create, edit, deactivate /
  activate), "Personel" (create with login, edit, services, working hours, deactivate / activate) (D-46).
- API: admin-only `GET /api/staff/{id}/details` so editing keeps the phone number (D-45).
- New integration tests: shift / day off, exclude own appointment (owner and admin yes, other customer and anonymous
  no; fails without the fix), staff details for admins only.
- Review fixes: saving a staff member's services no longer deletes assignments to deactivated services (D-47,
  two integration tests); the working-hours conflict message shows dates in Turkish ("7 Aralık 2026 Pazartesi
  11:15"); the staff details test also checks a staff user (403).
- Checks: 30 unit + 99 integration tests pass (`dotnet test -c Release`); `npm run build` and `npm run lint` clean.
  Tried in a browser (desktop and 375 px) against a throw-away database: service form errors and duplicate name,
  staff create with services and working hours (invalid row highlighted), day off / full day messages, reschedule
  10:00 → 10:15, staff schedule and working-hours change refused with the conflicting appointment listed, staff
  blocked from admin pages, deactivation refused with a link to the staff member's appointments.

### Try it

1. Start the API and the web app as in stage 6a.
2. Log in as the admin (seed credentials from your user-secrets) → you land on "Randevular".
3. "Hizmetler" → "Yeni hizmet" → save; try the same name again → "Bu adla bir hizmet zaten var".
4. "Personel" → "Yeni personel" (email, password, phone) → on the detail page tick services, set working hours, save.
5. Log out, book an appointment for that staff member as a customer, then "Ertele" → the next 15-minute time is offered.
6. Log in as the staff member → "Randevularım" shows it; "Çalışma saatlerim" → shorten that day → 409 with the list.
7. As admin: "Personel" → the staff member → "Pasifleştir" → refused with a link to their appointments.

## Stage 7: Docker Compose, GitHub Actions, README

- Docker: `src/AppointmentSystem.Api/Dockerfile` (SDK build → ASP.NET runtime, non-root), `web/Dockerfile`
  (Node build → nginx), `web/nginx.conf`, `docker-compose.yml` (db + api + web, only the web port published),
  `.env.example`, `.dockerignore` files.
- API: migrations on startup when `Database:MigrateOnStartup=true` (Compose only, D-48); forwarded headers
  accepted only from `ReverseProxy:KnownProxies` (D-49); `GET /api/health` (D-51).
- CI: `.github/workflows/ci.yml` with backend, web and docker jobs (D-50).
- README rewritten in English: features, screenshot list, architecture, double-booking approach, Docker and
  local setup, tests, CI badge, troubleshooting.
- Tests: `ForwardedHeadersTests` (5) and a health test. 30 unit + 105 integration tests pass locally.
  The forwarded-headers tests were run against two broken variants (middleware removed; every sender trusted):
  each made three tests fail.

### Verified only in CI (Docker cannot run on the development machine)

Not run locally: the Docker image builds, `docker compose up`, nginx, the startup migration on an empty
database, the Linux SQL Server container, the integration tests on Linux, and the workflow itself.
Checked locally instead: `dotnet publish` of the API (same command as the Dockerfile), `npm run build`/`lint`,
the shell scripts in the workflow (`bash -n`). The first CI run is the real test; its result must be checked.

### Try it

1. Push the branch and open the **Actions** tab: all three jobs should be green; the README badge shows the result.
2. With Docker available: `Copy-Item .env.example .env`, fill in the values, `docker compose up --build -d`,
   open <http://localhost:8080>, log in with the `SEED_ADMIN_*` account.
3. <http://localhost:8080/api/health> → `Healthy`.
4. Six wrong logins in a minute → the sixth gets the "too many attempts" message.

## Stage 8: Notifications (mock WhatsApp)

- `Notifications/`: `INotificationSender`, `LoggingNotificationSender` (mock, logs only), `NotificationQueue`
  (bounded in-memory channel), `NotificationDispatcher` (background service), `AppointmentNotifier`,
  `NotificationText` (Turkish texts), `PhoneMask`.
- Book, reschedule and cancel notify the customer after the commit (D-52); customer only (D-54).
- Tests: 11 unit (texts, masking, mock log, dispatcher continues after a failure, full queue) and 5 integration
  (all three events, sent after commit with locks released, failing sender, no phone number, response does not
  wait for the sender). The after-commit test was run against a variant that queues before the commit: it failed.
- Checks: 41 unit + 110 integration tests pass (`dotnet test -c Release`).
- Stage 7 confirmed: the first CI runs on `main` were green, including the Docker job.

### Try it

1. Start the API, register a customer **with** a phone number, book, reschedule and cancel an appointment.
2. In the API console: three lines `[MOCK WhatsApp, not sent] ...` with Turkish texts and `+**********xx`.
3. Register a customer **without** a phone number and do the same: everything works, no `[MOCK WhatsApp` lines.
4. With Docker: `docker compose logs api` shows the same lines.

## Stage 9: UI redesign and optional demo data

- New look on every page (D-57, D-58): Outfit font bundled from `@fontsource/outfit`, purple / yellow theme,
  28px radius. Booking page: purple hero with a floating decoration, numbered step cards (1 Hizmet, 2 Personel
  with initials avatars, 3 Saat), an "Özet" card with the total and "Randevuyu onayla" (sticky on wide screens,
  below the steps on mobile). Other pages: small purple header, status badges, skeleton loaders, empty and error
  states, a celebration after booking ("Randevun oluşturuldu. Görüşmek üzere!").
- Narrow screens (< 720px): the top menu is a "Menü" disclosure button (`aria-expanded`, closes on Escape with
  focus back on the button, on navigation and on logout) that opens a full-width list of 44px items, for all
  three roles and visitors. From 720px up the one-row menu is unchanged.
- New components: `Page`, `Avatar`; `Status` rewritten (skeletons, empty state, alerts with icons, celebration).
  Behaviour, API calls and permissions unchanged.
- Demo data (D-55, D-56): `Features/Demo/DemoDataSeeder.cs`, switched on with `Database:SeedDemoData` and a
  `DemoData:Password`; Compose `SEED_DEMO_DATA` / `DEMO_PASSWORD`.
- Tests: 3 integration tests (empty database is filled and the accounts can log in; a second run adds nothing;
  no password → nothing added + warning). The re-run test was checked against a seeder without the "has services"
  guard: it failed.
- Checked in the browser (throw-away database, demo data on): full booking as a demo customer with the
  celebration, mobile width 375px (no horizontal scroll, smallest touch target 44px, summary below the steps),
  keyboard focus ring, admin staff and schedule pages, 404 empty state. Reduced motion was checked by reading the
  CSS rule, not by switching the OS setting.
- Checks: 41 unit + 113 integration tests pass (`dotnet test -c Release`); `npm run lint` and `npm run build` clean.

### Try it

1. On a new, empty database: `dotnet user-secrets set "DemoData:Password" "<demo-password>" --project src/AppointmentSystem.Api`
   and `dotnet user-secrets set "Database:SeedDemoData" "true" --project src/AppointmentSystem.Api`, then start the API.
   The console says `Demo data added: 5 services, 3 staff members, 3 customers, 7 appointments.`
2. Log in as `ayse.demir@example.com` with the demo password, book a time and watch the celebration.
3. Turn on "reduce motion" in the OS (Windows: Settings → Accessibility → Visual effects → Animation effects off)
   and reload: no movement.
