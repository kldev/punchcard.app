import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API in development: `dotnet run --project src/Punchcard.Api` (profile http, port 5176). API_URL changes it.
const api = process.env.API_URL ?? 'http://localhost:5176'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': path.resolve(import.meta.dirname, './src'),
    },
  },
  // The production build goes straight into the API's wwwroot: one host serves the API and the SPA.
  build: {
    outDir: '../src/Punchcard.Api/wwwroot',
    emptyOutDir: true,
  },
  server: {
    // Vite serves the front and passes the API on: one origin, no CORS, the session cookie works as in production.
    proxy: {
      '/api': api,
      '/health': api,
      '/openapi': api,
    },
  },
})
