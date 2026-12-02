import { Route, Routes } from 'react-router'
import { Layout } from './components/Layout'
import { RequireAuth } from './components/RequireAuth'
import { BookPage } from './pages/BookPage'
import { LoginPage } from './pages/LoginPage'
import { MyAppointmentsPage } from './pages/MyAppointmentsPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { RegisterPage } from './pages/RegisterPage'
import { ReschedulePage } from './pages/ReschedulePage'

export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<BookPage />} />
        <Route path="login" element={<LoginPage />} />
        <Route path="register" element={<RegisterPage />} />
        <Route
          path="appointments"
          element={
            <RequireAuth role="Customer">
              <MyAppointmentsPage />
            </RequireAuth>
          }
        />
        <Route
          path="appointments/:id/reschedule"
          element={
            <RequireAuth role="Customer">
              <ReschedulePage />
            </RequireAuth>
          }
        />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
