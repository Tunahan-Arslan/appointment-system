import { Navigate, Route, Routes } from 'react-router'
import { useAuth } from './auth/useAuth'
import { Layout } from './components/Layout'
import { RequireAuth } from './components/RequireAuth'
import { AdminServicesPage } from './pages/admin/AdminServicesPage'
import { AdminStaffDetailPage } from './pages/admin/AdminStaffDetailPage'
import { AdminStaffPage } from './pages/admin/AdminStaffPage'
import { BookPage } from './pages/BookPage'
import { LoginPage } from './pages/LoginPage'
import { MyAppointmentsPage } from './pages/MyAppointmentsPage'
import { MyHoursPage } from './pages/MyHoursPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { RegisterPage } from './pages/RegisterPage'
import { ReschedulePage } from './pages/ReschedulePage'
import { SchedulePage } from './pages/SchedulePage'

/** Visitors and customers start with booking; staff and admins with their appointment list. */
function Home() {
  const { session } = useAuth()
  const role = session?.user.role
  return role === 'Staff' || role === 'Admin' ? <Navigate to="/schedule" replace /> : <BookPage />
}

export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Home />} />
        <Route path="login" element={<LoginPage />} />
        <Route path="register" element={<RegisterPage />} />

        {/* Customer */}
        <Route
          path="appointments"
          element={
            <RequireAuth roles={['Customer']}>
              <MyAppointmentsPage />
            </RequireAuth>
          }
        />
        <Route
          path="appointments/:id/reschedule"
          element={
            <RequireAuth roles={['Customer', 'Admin']}>
              <ReschedulePage />
            </RequireAuth>
          }
        />

        {/* Staff and admin */}
        <Route
          path="schedule"
          element={
            <RequireAuth roles={['Staff', 'Admin']}>
              <SchedulePage />
            </RequireAuth>
          }
        />
        <Route
          path="my-hours"
          element={
            <RequireAuth roles={['Staff']}>
              <MyHoursPage />
            </RequireAuth>
          }
        />

        {/* Admin */}
        <Route
          path="admin/services"
          element={
            <RequireAuth roles={['Admin']}>
              <AdminServicesPage />
            </RequireAuth>
          }
        />
        <Route
          path="admin/staff"
          element={
            <RequireAuth roles={['Admin']}>
              <AdminStaffPage />
            </RequireAuth>
          }
        />
        <Route
          path="admin/staff/:id"
          element={
            <RequireAuth roles={['Admin']}>
              <AdminStaffDetailPage />
            </RequireAuth>
          }
        />

        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
