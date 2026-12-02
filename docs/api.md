# API endpoints

Base path: `/api`. JSON in and out. Errors use ProblemDetails (see architecture.md).
Interactive documentation is served by Swagger UI in development.

Roles: **A** = Admin, **S** = Staff, **C** = Customer, **Anon** = no login needed.

## Auth

| Method | Path | Who | Description |
|---|---|---|---|
| POST | `/api/auth/register` | Anon | Customer self-registration. Body: `{ fullName, email, password, phoneNumber? }`. No role field: always `Customer`. 201, 400 (validation), 409 (email taken) |
| POST | `/api/auth/login` | Anon | Body: `{ email, password }`. Returns `{ accessToken, expiresAt, user }`. 401 with one generic message for any failure. **Rate limited:** 5 attempts per minute per IP, then 429 with `Retry-After` |
| GET | `/api/auth/me` | A, S, C | Current user's profile. `staffId` is set for staff users (needed to edit their own working hours) |

Rules: email is case-insensitive (stored lower case); password 8–128 characters; phone number optional,
E.164 (`+905551234567`).

Calling a protected endpoint: send `Authorization: Bearer <accessToken>`.
Every endpoint requires a login unless marked **Anon** (fallback policy). This also means that
an anonymous request to a URL that does not exist gets 401, not 404.

## Health

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/health` | Anon | Plain text `Healthy` (200) when the API can reach the database, `Unhealthy` (503) otherwise. Used by the Docker smoke test in CI (D-51) |

## Business

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/business` | Anon | `{ timeZone, slotIntervalMinutes }`. `timeZone` is an IANA id (`Europe/Istanbul`) that browsers understand; clients show all times in this zone (D-42) |

## Services

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/services?includeInactive=` | Anon | Active services. `includeInactive=true` is honoured for admins only |
| GET | `/api/services/{id}` | Anon | One service. Inactive → 404 unless admin |
| POST | `/api/services` | A | Create. Body: `{ name, description?, durationMinutes, price }`. 201, 400, 409 (name exists) |
| PUT | `/api/services/{id}` | A | Full update. Body adds `isActive` (`true` reactivates) |
| DELETE | `/api/services/{id}` | A | **Deactivate** (soft delete), 204. The row and existing appointments stay |

Rules: duration 5–480 minutes in steps of 5; price 0–1,000,000; names unique, compared with Turkish
case rules (`SAÇ KESİMİ` = `saç kesimi`). Changing duration or price does not affect existing appointments.

## Staff

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/staff?serviceId=&includeInactive=` | Anon | Active staff, optionally only those offering an (active) service |
| GET | `/api/staff/{id}` | Anon | One staff member with their active services. Inactive → 404 unless admin |
| POST | `/api/staff` | A | **Only way to create a staff account.** Body: `{ fullName, email, password, phoneNumber?, title? }`. Creates the login (role Staff) and the staff profile in one transaction. 201, 400, 409 |
| PUT | `/api/staff/{id}` | A | Body: `{ fullName, phoneNumber?, title?, isActive }` |
| GET | `/api/staff/{id}/details` | A | Like `GET /api/staff/{id}` plus `email`, `phoneNumber` and `inactiveServices` (assignments to deactivated services, D-47). Contact data stays out of the public response. Used by the admin edit form, because `PUT` replaces the phone number (D-45) |
| DELETE | `/api/staff/{id}` | A | **Deactivate** (soft delete), 204. Hidden from lists, cannot be booked, **cannot log in**. Rows and history stay |
| PUT | `/api/staff/{id}/services` | A | Body: `{ serviceIds: [..] }`. Replaces the list of **active** services. Assignments to inactive services are kept and come back when the service is reactivated (D-47). Unknown ids, or inactive ids that are not assigned → 400 |
| GET | `/api/staff/{id}/working-hours` | Anon | Weekly schedule, Monday first. Days not listed are days off |
| PUT | `/api/staff/{id}/working-hours` | A, S (own) | Replaces the whole weekly schedule. Another staff member's schedule → 403 |

Public staff responses contain name, title and services only; no email or phone number.

Working hours body:

```json
{
  "days": [
    { "dayOfWeek": "Monday", "startTime": "09:00", "endTime": "18:00" },
    { "dayOfWeek": "Saturday", "startTime": "10:00", "endTime": "14:00" }
  ]
}
```

Rules: one shift per day (two entries for the same day → 400, they would overlap), `endTime > startTime`,
times in 5-minute steps, local business time. Enums are sent and returned as names (`"Monday"`).
Changing the schedule does not move or cancel existing appointments.

## Availability

| Method | Path | Who | Description |
|---|---|---|---|
| GET | `/api/availability?staffId=&serviceId=&date=YYYY-MM-DD&excludeAppointmentId=` | Anon | Free start times for that local date and the staff member's shift (`null` on a day off). 404 if the service is inactive or the staff member is inactive / does not offer it |

`excludeAppointmentId` (optional, for rescheduling): that appointment is not counted as busy, so it can move by less
than its own length (10:00 → 10:15). It is only honoured when the caller is signed in and may see that appointment
(owner, its staff member, admin); otherwise it is silently ignored, so nobody learns about other people's bookings (D-44).

The result is a snapshot: a slot shown here can be taken by someone else before you book; booking then returns 409.

Example response:

```json
{
  "date": "2026-12-10",
  "timeZone": "Europe/Istanbul",
  "shift": { "start": "09:00:00", "end": "18:00:00" },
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
| POST | `/api/appointments` | C, A | Book. Body: `{ staffId, serviceId, start, notes?, customerId? }`. `customerId` is required for admins and ignored for customers. 201 / 400 / 409 / 503 |
| POST | `/api/appointments/{id}/cancel` | A, S (own), C (own) | Cancel a scheduled future appointment. 200 / 400 (started) / 404 / 409 (already cancelled) |
| POST | `/api/appointments/{id}/reschedule` | A, C (own) | Move to a new start time, optionally to another staff member. Body: `{ start, staffId? }`. 200 / 400 / 404 / 409 / 503 |

`start` must contain an offset, e.g. `"2030-01-07T10:00:00+03:00"`. Responses show times in the business
time zone. Booking and rescheduling return **409 Conflict** when the time is no longer free.
After a successful book, reschedule or cancel the customer is notified in the background (mock WhatsApp
sender, logs only, D-52). The response never waits for it, and a notification problem never changes it.
"Own" means the id in the caller's token matches; otherwise the API answers **404**.

**503 Service Unavailable** (with `Retry-After: 1`) means the database could not complete the request in time
(lock wait timeout or deadlock). Nothing was saved; the same request can be sent again.

Related rules on other endpoints (decisions D-35, D-36):

- `DELETE /api/staff/{id}` (and `PUT` with `isActive: false`) → **409** while the staff member has scheduled
  appointments that have not ended yet. Deactivating a service is always allowed; its appointments stay.
- `PUT /api/staff/{id}/working-hours` → **409** if an upcoming appointment would fall outside the new hours;
  the response lists them.

### Booking rules

The full table is in [architecture.md](architecture.md#booking-rules-create-and-reschedule).
Create and reschedule share the same rules:

- The staff member must be active and offer the service.
- The appointment must be in the future, on the slot grid, and fully inside the staff member's
  working hours for that day (400 otherwise).
- It must not overlap another scheduled appointment of the same staff member, nor another
  scheduled appointment of the same customer (409). Cancelled appointments are ignored and
  back-to-back appointments (`10:00–10:30`, `10:30–11:00`) are allowed.
- Duration and price are copied from the service at booking time; reschedule keeps them.
- Cancel and reschedule are only allowed for **scheduled** appointments that have not started yet.

`cancel` and `reschedule` are `POST` actions instead of `PATCH`/`PUT`, because they are
business operations with their own rules, not generic field updates.
