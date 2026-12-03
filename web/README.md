# Web app (React + TypeScript + Vite)

UI of the appointment system for customers, staff and admins. UI text is Turkish; code and comments are English.
How to run it together with the API: see the main [README](../README.md#5-run-the-web-app).

## Structure

```
src/
├── api/          # fetch wrapper (token, ProblemDetails → ApiError), endpoints, types, Turkish error messages
├── auth/         # session in sessionStorage, AuthProvider + useAuth
├── business/     # loads GET /api/business (time zone) once
├── components/   # Layout (role menus), Page (purple header / hero), Avatar, RequireAuth, SlotPicker,
│                 # AppointmentItem, WorkingHoursEditor, Field, Status (skeletons, empty/error/success states)
├── lib/          # useLoad, useFlashNotice, form validation, appointment grouping, formatting, safe redirect
└── pages/        # Book, MyAppointments, Reschedule, Login, Register, Schedule (staff/admin), MyHours (staff)
    └── admin/    # Services, Staff list, Staff detail
```

## Dependencies

Only `react`, `react-dom`, `react-router` and `@fontsource/outfit` (the Outfit font files, bundled by Vite so no
font CDN is contacted) at runtime. No UI kit, no state or data-fetching library: plain `fetch` and plain CSS
(`src/index.css`, theme variables at the top). Animations are CSS only and stop under `prefers-reduced-motion`.
See decisions D-43, D-57 and D-58 in [docs/decisions.md](../docs/decisions.md).
