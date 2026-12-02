# Database design

SQL Server, managed with Entity Framework Core migrations (code-first).
Migrations live in `src/AppointmentSystem.Api/Data/Migrations`, mappings in `Data/Configurations`.

**Collation.** Every text column is created with `Turkish_CI_AS` (case-insensitive, accent-sensitive,
Turkish casing rules), set per column by a model convention, so the server's default collation does not
matter (decision D-29). Emails are additionally stored in lower case (invariant culture).

**C# names vs. table names.** The staff entity is called `StaffMember` in C# (table `Staff`,
foreign key columns `StaffId`), and the join entity is `StaffMemberService` (table `StaffServices`).
A class named `Staff` would clash with the `Features.Staff` namespace, and `StaffService` reads like
"a service class for staff". The database keeps the short names from this document.

## Entity relationship diagram

```mermaid
erDiagram
    Users ||--o| Staff : "is (if role = Staff)"
    Users ||--o{ Appointments : "books (as customer)"
    Staff ||--o{ WorkingHours : has
    Staff ||--o{ StaffServices : offers
    Services ||--o{ StaffServices : "offered by"
    Staff ||--o{ Appointments : "is booked for"
    Services ||--o{ Appointments : "is booked as"

    Users {
        int Id PK
        nvarchar FullName
        nvarchar Email UK
        nvarchar PhoneNumber
        nvarchar PasswordHash
        tinyint Role
        bit IsActive
        datetime2 CreatedAtUtc
    }
    Staff {
        int Id PK
        int UserId FK,UK
        nvarchar Title
        bit IsActive
    }
    Services {
        int Id PK
        nvarchar Name UK
        nvarchar Description
        int DurationMinutes
        decimal Price
        bit IsActive
    }
    StaffServices {
        int StaffId PK,FK
        int ServiceId PK,FK
    }
    WorkingHours {
        int Id PK
        int StaffId FK
        tinyint DayOfWeek
        time StartTime
        time EndTime
    }
    Appointments {
        int Id PK
        int CustomerId FK
        int StaffId FK
        int ServiceId FK
        datetime2 StartUtc
        datetime2 EndUtc
        decimal Price
        tinyint Status
        nvarchar Notes
        datetime2 CreatedAtUtc
        datetime2 CancelledAtUtc
        rowversion RowVersion
    }
```

## Tables

### Users
Everyone who can log in.

| Column | Type | Rules |
|---|---|---|
| Id | int identity | PK |
| FullName | nvarchar(100) | required |
| Email | nvarchar(256) | required, **unique**, stored lower-case |
| PhoneNumber | nvarchar(20) | optional, E.164 format (`+905551234567`), used for notifications |
| PasswordHash | nvarchar(max) | required, output of `PasswordHasher<T>` |
| Role | tinyint | `1 = Admin, 2 = Staff, 3 = Customer` |
| IsActive | bit | inactive users cannot log in |
| CreatedAtUtc | datetime2 | |

### Staff
Staff-specific data. One-to-one with a `Users` row whose role is `Staff`.

| Column | Type | Rules |
|---|---|---|
| Id | int identity | PK |
| UserId | int | FK → Users, **unique** |
| Title | nvarchar(100) | e.g. "Hair stylist" |
| IsActive | bit | inactive staff do not appear in availability |

This row is also the **lock target** when booking (see architecture.md).

### Services
What the business sells.

| Column | Type | Rules |
|---|---|---|
| Id | int identity | PK |
| Name | nvarchar(100) | required, unique |
| Description | nvarchar(500) | optional |
| DurationMinutes | int | `> 0`, multiple of 5 (check constraint) |
| Price | decimal(10,2) | `>= 0` |
| IsActive | bit | deleting a service only deactivates it, because old appointments reference it |

### StaffServices
Which staff member can perform which service (many-to-many).

| Column | Type | Rules |
|---|---|---|
| StaffId | int | PK part, FK → Staff |
| ServiceId | int | PK part, FK → Services |

### WorkingHours
Weekly schedule. One continuous shift per staff member per weekday.

| Column | Type | Rules |
|---|---|---|
| Id | int identity | PK |
| StaffId | int | FK → Staff |
| DayOfWeek | tinyint | `0 = Sunday ... 6 = Saturday` (same as .NET `DayOfWeek`) |
| StartTime | time | local business time |
| EndTime | time | local business time, check: `EndTime > StartTime` |

Unique index on `(StaffId, DayOfWeek)`. A day with no row is a day off.

### Appointments

| Column | Type | Rules |
|---|---|---|
| Id | int identity | PK |
| CustomerId | int | FK → Users |
| StaffId | int | FK → Staff |
| ServiceId | int | FK → Services |
| StartUtc | datetime2 | UTC |
| EndUtc | datetime2 | UTC, = start + service duration at booking time; check: `EndUtc > StartUtc` |
| Price | decimal(10,2) | service price at booking time, `>= 0` |
| Status | tinyint | `1 = Scheduled, 2 = Cancelled` |
| Notes | nvarchar(500) | optional |
| CreatedAtUtc | datetime2 | |
| CancelledAtUtc | datetime2 | null unless cancelled |
| RowVersion | rowversion | optimistic concurrency for cancel / reschedule edits |

`EndUtc` and `Price` are **snapshots** taken at booking time (not read from the service
each time), so changing a service's duration or price later does not change existing
appointments. The service name is not copied: renaming "Haircut" to "Men's haircut" is
fine to show on old appointments too.

Cancelled appointments stay in the table (history) with `Status = 2`. Overlap checks only
look at `Status = 1`.

`Users` (customer) and `Staff` rows are the **lock targets** when booking, always locked in that order.

## Indexes

| Table | Index | Purpose |
|---|---|---|
| Users | unique `(Email)` | login lookup, no duplicate accounts |
| Staff | unique `(UserId)` | enforce 1:1 |
| Services | unique `(Name)` | no duplicate services |
| WorkingHours | unique `(StaffId, DayOfWeek)` | one shift per day |
| Appointments | `(StaffId, StartUtc)` include `(EndUtc)`, filtered `WHERE Status = 1` | fast overlap check and availability query |
| Appointments | `(CustomerId, StartUtc)` include `(EndUtc, Status)` | "my appointments" list and the customer overlap check |

## Delete behaviour

- Foreign keys use `Restrict` (no cascade delete) on appointment relationships: history must not
  disappear when a service or staff member is removed. Removal is done with `IsActive = false`.
- `StaffServices` and `WorkingHours` cascade when a staff row is deleted (they have no meaning alone).

## Out of scope for now

- Breaks within a day, holidays and one-off time off
- Multiple branches / locations
- Several time zones
