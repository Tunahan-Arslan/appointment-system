# API endpoints

Base path: `/api`. JSON in and out. Errors use ProblemDetails (see architecture.md).
Interactive documentation is served by Swagger UI in development.

Roles: **A** = Admin, **S** = Staff, **C** = Customer, **Anon** = no login needed.

## Auth

| Method | Path | Who | Description |
|---|---|---|---|
| POST | `/api/auth/register` | Anon | Customer self-registration |
| POST | `/api/auth/login` | Anon | Returns `{ accessToken, expiresAt, user }` |
| GET | `/api/auth/me` | A, S, C | Current user's profile |

## Services

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/services` | Anon | Active services |
| GET | `/api/services/{id}` | Anon | One service |
| POST | `/api/services` | A | Create |
| PUT | `/api/services/{id}` | A | Update |
| DELETE | `/api/services/{id}` | A | Deactivate (soft delete) |

## Staff

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/staff?serviceId=` | Anon | Active staff, optionally only those offering a service |
| GET | `/api/staff/{id}` | Anon | One staff member with their services |
| POST | `/api/staff` | A | Create staff (creates the user account and the staff row) |
| PUT | `/api/staff/{id}` | A | Update title / active flag |
| PUT | `/api/staff/{id}/services` | A | Replace the list of service ids this staff member offers |
| GET | `/api/staff/{id}/working-hours` | Anon | Weekly schedule |
| PUT | `/api/staff/{id}/working-hours` | A, S (own) | Replace the whole weekly schedule |

## Availability

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/availability?staffId=&serviceId=&date=YYYY-MM-DD` | Anon | Free start times for that local date |

Example response:

```json
{
  "date": "2026-12-10",
  "timeZone": "Europe/Istanbul",
  "slots": [
    { "start": "2026-12-10T09:00:00+03:00", "end": "2026-12-10T09:45:00+03:00" },
    { "start": "2026-12-10T09:15:00+03:00", "end": "2026-12-10T10:00:00+03:00" }
  ]
}
```

## Appointments

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/appointments?from=&to=&staffId=` | A, S, C | List. Customer: own. Staff: own. Admin: all |
| GET | `/api/appointments/{id}` | A, S, C | One appointment (same visibility as above, otherwise 404) |
| POST | `/api/appointments` | C, A | Book. Body: `{ staffId, serviceId, start, notes?, customerId? }` (`customerId` only for admin) |
| POST | `/api/appointments/{id}/cancel` | A, S (own), C (own) | Cancel a scheduled future appointment |
| POST | `/api/appointments/{id}/reschedule` | A, C (own) | Move to a new start time. Body: `{ start }` |

Booking and rescheduling return **409 Conflict** when the time is no longer free.

### Booking rules

- The staff member must be active and offer the service.
- The appointment must be in the future and fully inside the staff member's working hours.
- It must not overlap another scheduled appointment of the same staff member
  (enforced with a row lock, also for concurrent requests).
- Cancel and reschedule are only allowed for **scheduled** appointments that have not started yet.

`cancel` and `reschedule` are `POST` actions instead of `PATCH`/`PUT`, because they are
business operations with their own rules, not generic field updates.
