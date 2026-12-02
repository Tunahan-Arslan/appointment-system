# Web app (React + TypeScript + Vite)

UI of the appointment system for customers, staff and admins. UI text is Turkish; code and comments are English.
How to run it together with the API: see the main [README](../README.md#5-run-the-web-app).

## Structure

```
src/
├── api/          # fetch wrapper (token, ProblemDetails → ApiError), endpoints, types, Turkish error messages
├── auth/         # session in sessionStorage, AuthProvider + useAuth
├── business/     # loads GET /api/business (time zone) once
├── components/   # Layout (role menus), RequireAuth, SlotPicker, AppointmentItem, WorkingHoursEditor, Field,
│                 # loading/empty/error states
├── lib/          # useLoad, useFlashNotice, form validation, appointment grouping, formatting, safe redirect
└── pages/        # Book, MyAppointments, Reschedule, Login, Register, Schedule (staff/admin), MyHours (staff)
    └── admin/    # Services, Staff list, Staff detail
```

## Dependencies

Only `react`, `react-dom` and `react-router` at runtime. No UI kit, no state or data-fetching library:
plain `fetch` and plain CSS (`src/index.css`). See decision D-43 in [docs/decisions.md](../docs/decisions.md).
