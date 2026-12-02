import { defineConfig, devices } from '@playwright/test';
import os from 'node:os';
import path from 'node:path';

const API_PORT = 5180;
const WEB_PORT = 5174;

// A fresh database per run: tests always start from the same seeded state.
const databasePath = path.join(os.tmpdir(), `dispute-portal-e2e-${process.pid}.db`);

/**
 * End-to-end tests drive a real browser against the real stack: the .NET API (fresh SQLite database,
 * demo seed, background workers running fast) behind the Vite dev server's same-origin proxy.
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  workers: 1,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI
    ? [['github'], ['html', { open: 'never' }]]
    : [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: `http://localhost:${WEB_PORT}`,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } },
  ],
  webServer: [
    {
      command: 'dotnet run --project ../src/DisputePortal.Api --no-launch-profile',
      url: `http://localhost:${API_PORT}/health/ready`,
      timeout: 180_000,
      reuseExistingServer: false,
      stdout: 'ignore',
      stderr: 'pipe',
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: `http://localhost:${API_PORT}`,
        ConnectionStrings__Default: `Data Source=${databasePath}`,
        // Speed the simulated back-office up so a full lifecycle fits in one test.
        DisputeProcessing__PollInterval: '00:00:01',
        DisputeProcessing__ReviewAfter: '00:00:02',
        DisputeProcessing__DecisionAfter: '00:00:06',
        Notifications__PollInterval: '00:00:01',
        RateLimiting__LoginPermitsPerMinute: '100',
      },
    },
    {
      command: `npm run dev -- --port ${WEB_PORT} --strictPort`,
      url: `http://localhost:${WEB_PORT}`,
      timeout: 60_000,
      reuseExistingServer: false,
      env: { API_PROXY_TARGET: `http://localhost:${API_PORT}` },
    },
  ],
});
