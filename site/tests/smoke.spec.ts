import { expect, test, type Page } from '@playwright/test';

// ADR 18 decision 8: every page of the export loads without a console error, a demo becomes interactive once
// WebAssembly starts, and the theme and flavour switches work. The checks the exporter makes (links, demo names, API
// parts) run before this, at export time.

/** @param {Page} page @returns {string[]} the console errors and page errors, collected as the page runs */
function collectErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push(message.text());
  });
  page.on('pageerror', (error) => errors.push(error.message));
  return errors;
}

test('every page in llms.txt loads without errors', async ({ page, request }) => {
  const index = await (await request.get('llms.txt')).text();
  const links = [...index.matchAll(/\]\((https?:\/\/[^)]+)\)/g)].map((match) => new URL(match[1]!).pathname);
  expect(links.length).toBeGreaterThan(3);

  const errors = collectErrors(page);
  for (const path of links) {
    const response = await page.goto(path.replace(/^\/Iodine\.Headless\.Blazor\//, ''));
    expect(response?.status(), path).toBe(200);
    await expect(page.locator('h1').first(), path).toBeVisible();
  }
  expect(errors).toEqual([]);
});

test('an address that is not a page answers with the not-found page', async ({ page }) => {
  const response = await page.goto('no/such/page');
  expect(response?.status()).toBe(404);
  await expect(page.locator('h1')).toHaveText('Page not found');
});

test.describe.configure({ timeout: 90_000 });

test('the switch demo toggles once WebAssembly starts, in both flavours', async ({ page }) => {
  const errors = collectErrors(page);
  await page.goto('components/switch');

  for (const flavour of ['css', 'tailwind']) {
    await page.locator(`[data-flavour-set="${flavour}"]`).first().click();
    const control = page.locator(`[data-flavour-panel="${flavour}"] [role="switch"]`).first();
    await expect(control).toBeVisible();
    await expect(control).toHaveAttribute('aria-checked', 'true');
    // The island is interactive once the WebAssembly runtime has attached; until then a click does nothing.
    await expect(async () => {
      await control.click();
      await expect(control).toHaveAttribute('aria-checked', 'false', { timeout: 1_000 });
    }).toPass({ timeout: 60_000 });
  }
  expect(errors).toEqual([]);
});

test('the popover demo opens its popup', async ({ page }) => {
  await page.goto('components/popover');
  const trigger = page.locator('[data-flavour-panel="css"] button', { hasText: 'Notifications' }).first();
  // A click before the island attaches does nothing; once attached, the trigger reports the popup as open.
  await expect(async () => {
    if ((await trigger.getAttribute('aria-expanded')) !== 'true') await trigger.click();
    await expect(trigger).toHaveAttribute('aria-expanded', 'true', { timeout: 1_000 });
  }).toPass({ timeout: 60_000 });
  await expect(page.locator('.Popover-Popup .Popover-Description')).toHaveText('You are all caught up. Good job!');
});

test('the theme switch changes the theme and remembers it', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await page.goto('');
  const html = page.locator('html');
  await expect(html).toHaveAttribute('data-theme', 'light');
  await page.getByRole('button', { name: /theme/i }).click();
  await expect(html).toHaveAttribute('data-theme', 'dark');
  await page.reload();
  await expect(html).toHaveAttribute('data-theme', 'dark');
});
