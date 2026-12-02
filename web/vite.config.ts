/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The server's URL, which Aspire passes to Vite on a local run; a bare `npm run dev` has none, so
// nothing reaches the server.
const server = process.env.SERVER_HTTPS || process.env.SERVER_HTTP

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': { target: server },
    },
  },
  test: {
    environment: 'node',
  },
})
