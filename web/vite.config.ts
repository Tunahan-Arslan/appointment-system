import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// In development the browser only talks to the Vite server. Requests to /api are forwarded to the
// ASP.NET Core API, so the browser sees a single origin and the API needs no CORS configuration (D-41).
// Override the target with the API_URL environment variable if the API runs elsewhere.
const apiUrl = process.env.API_URL ?? 'http://localhost:5236'

export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': { target: apiUrl },
    },
  },
})
