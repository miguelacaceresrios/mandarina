import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: '.',
  workers: 1,
  forbidOnly: Boolean(process.env.CI),
  use: {
    baseURL: process.env.URL ?? 'http://localhost:8080',
    locale: 'es-CO',
    launchOptions: { executablePath: process.env.CHROME },
  },
});
