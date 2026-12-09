/// <reference types="node" />
import { defineConfig } from '@playwright/test';

// The documentation site's smoke test (ADR 18 decision 8): it runs against the static export, served under the base
// path GitHub Pages uses, never against the fixture host, and is not part of L4.
const host = 'http://127.0.0.1:5310';
const inCi = !!process.env.CI;
const exportFolder = process.env.SITE_EXPORT ?? 'artifacts/site';

export default defineConfig({
  testDir: 'tests',
  retries: 0,
  forbidOnly: inCi,
  reporter: inCi ? [['github'], ['list']] : [['list']],
  use: {
    baseURL: `${host}/Iodine.Headless.Blazor/`,
    trace: 'retain-on-failure',
  },
  webServer: {
    command: `node site/tests/serve.mjs ${exportFolder} 5310`,
    cwd: '..',
    url: `${host}/Iodine.Headless.Blazor/`,
    reuseExistingServer: !inCi,
    timeout: 30_000,
  },
});
