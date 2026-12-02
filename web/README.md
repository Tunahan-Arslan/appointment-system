# Web app (React + TypeScript + Vite)

Customer-facing UI of the appointment system. UI text is Turkish; code and comments are English.
How to run it together with the API: see the main [README](../README.md#5-run-the-web-app).

## Structure

```
src/
├── api/          # fetch wrapper (token, ProblemDetails → ApiError), endpoints, types, Turkish error messages
├── auth/         # session in sessionStorage, AuthProvider + useAuth
├── business/     # loads GET /api/business (time zone) once
├── components/   # Layout, RequireAuth, SlotPicker, loading/empty/error states
├── lib/          # useLoad (data loading), date/price formatting, safe redirect
└── pages/        # Book, MyAppointments, Reschedule, Login, Register
```

## Dependencies

Only `react`, `react-dom` and `react-router` at runtime. No UI kit, no state or data-fetching library:
plain `fetch` and plain CSS (`src/index.css`). See decision D-43 in [docs/decisions.md](../docs/decisions.md).
