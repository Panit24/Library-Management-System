import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests drive a real browser against a running stack.
 *   Docker:  docker compose --profile e2e run --rm e2e     (E2E_BASE_URL=http://web)
 *   Local:   E2E_BASE_URL=http://localhost:5173 npm run e2e (API + Vite dev server running, demo seed loaded)
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false, // the journeys share one database; run them in order
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report' }]],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:3000',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'desktop-chromium', use: { ...devices['Desktop Chrome'] }, testIgnore: /responsive\.spec\.ts/ },
    { name: 'mobile-chromium', use: { ...devices['Pixel 7'] }, testMatch: /responsive\.spec\.ts/ },
  ],
});
