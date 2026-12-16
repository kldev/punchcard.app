import { defineConfig } from '@playwright/test'

/**
 * End-to-end tests of the page against the real API with the demo scenario software-house. `e2e/stack.sh` starts a
 * separate docker compose project (punchcard-e2e, API with the page on :8095) from a clean database, so the tests never
 * touch the development data; `yarn e2e` walks the shell and saves screenshots to docs/screens.
 * Uses the installed Chrome (channel "chrome"), so Playwright downloads no browser.
 */
export default defineConfig({
  testDir: './e2e',
  workers: 1,
  fullyParallel: false,
  retries: 0,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: './playwright-report' }]],
  outputDir: './test-results',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8095',
    channel: 'chrome',
    viewport: { width: 1600, height: 960 },
    locale: 'en-GB',
    timezoneId: 'Europe/Warsaw',
    trace: 'retain-on-failure',
  },
})
