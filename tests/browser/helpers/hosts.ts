// The two fixture hosts Playwright's webServers start (playwright.config.ts; ADR 06 §2 and Amendments 2026-12-12). This
// module holds only the addresses, so the config imports it without the test fixtures.

/** The Debug fixture host, development warnings on: the config's `baseURL`, which every spec but the production ones uses. */
export const DEVELOPMENT_HOST = 'http://127.0.0.1:5197';

/** The fixture host published in Release, development warnings off (`productionTest`, helpers/production.ts). */
export const PRODUCTION_HOST = 'http://127.0.0.1:5198';
