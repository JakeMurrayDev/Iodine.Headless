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

test('select aligns its popup over the trigger and hides scroll arrows cleanly on reopen (issues 532, 534)', async ({ page }) => {
  await page.goto('components/select');
  await page.locator('[data-flavour-set="tailwind"]').first().click();

  const trigger = page.locator('.demo').first().locator('[data-flavour-panel="tailwind"] [role="combobox"]').first();
  await expect(trigger).toBeVisible();
  await expect(async () => {
    if ((await trigger.getAttribute('aria-expanded')) !== 'true') await trigger.click();
    await expect(trigger).toHaveAttribute('aria-expanded', 'true', { timeout: 1_000 });
  }).toPass({ timeout: 60_000 });

  const triggerBox = (await trigger.boundingBox())!;
  const positioner = page.locator('[data-base-ui-portal] [data-side]').first();
  await expect(positioner).toBeVisible();
  const posBox = (await positioner.boundingBox())!;

  // Aligned over the trigger, not snapped to the viewport top (`top: 10px`).
  expect(posBox.y).toBeGreaterThan(triggerBox.y - posBox.height);
  expect(posBox.y).toBeLessThan(triggerBox.y + triggerBox.height);
  expect(Math.abs(posBox.y - 10)).toBeGreaterThan(40);
  // Pre-attach `top: 0px` must be cleared so aligned placement does not pin the top edge.
  expect(await positioner.evaluate((el) => (el as HTMLElement).style.top)).not.toBe('0px');
});

test('portaled popups do not jump scroll or clip custom-container drawers, and site CSS does not bleed into demos (issues 535, 536, 537)', async ({ page }) => {
  // Combobox with input inside popup: opening must not scroll-jump to the bottom of the page.
  await page.goto('components/combobox');
  await page.locator('[data-flavour-set="tailwind"]').first().click();
  const inputInsideTrigger = page.locator('[data-flavour-panel="tailwind"] button', { hasText: 'Select country' }).first();
  await inputInsideTrigger.scrollIntoViewIfNeeded();
  const searchInput = page.locator('[data-base-ui-portal] input[placeholder="e.g. United Kingdom"]').first();
  await expect(async () => {
    await inputInsideTrigger.click();
    await expect(searchInput).toBeVisible({ timeout: 1_000 });
  }).toPass({ timeout: 60_000 });

  // Close and reopen once WASM is warm to verify zero scroll jump on open and static portal.
  await page.keyboard.press('Escape');
  await expect(searchInput).toHaveCount(0);
  // Position the trigger with room below it (clear of the sticky header's scroll-padding-top).
  await inputInsideTrigger.evaluate((el) => {
    const docTop = el.getBoundingClientRect().top + window.scrollY;
    window.scrollTo(0, Math.max(0, docTop - 160));
  });
  const beforeScrollY = await page.evaluate(() => window.scrollY);
  await inputInsideTrigger.click();
  await expect(searchInput).toBeVisible();
  const afterScrollY = await page.evaluate(() => window.scrollY);
  expect(Math.abs(afterScrollY - beforeScrollY)).toBeLessThan(5);
  expect(await page.locator('[data-base-ui-portal]').first().evaluate((el) => getComputedStyle(el).position)).toBe('static');
  // Tailwind `focus:-outline-offset-1` wins over site.css base `:focus-visible`.
  expect(await searchInput.evaluate((el) => getComputedStyle(el).outlineOffset)).toBe('-1px');

  // Navigation Menu (adaptiveOrigin): opens right below its trigger without a multi-thousand-px fly-in, and paints above the sticky header.
  await page.goto('components/navigation-menu');
  await page.locator('[data-flavour-set="tailwind"]').first().click();
  const navTrigger = page.locator('.demo').first().locator('[data-flavour-panel="tailwind"] button', { hasText: 'Overview' }).first();
  const navPos = page.locator('[data-base-ui-portal] [data-side]').first();
  await expect(async () => {
    await navTrigger.hover();
    await expect(navPos).toHaveCSS('opacity', '1', { timeout: 1_000 });
  }).toPass({ timeout: 60_000 });
  const navBox = (await navTrigger.boundingBox())!;
  const navPosBox = (await navPos.boundingBox())!;
  expect(Math.abs(navPosBox.y - (navBox.y + navBox.height) - 10)).toBeLessThan(2);
  expect(await page.locator('.site-shell').evaluate((el) => getComputedStyle(el).isolation)).toBe('isolate');

  // Drawer IndentProvider: custom-container backdrop fills the frame and DrawerTitle has no leaked .doc h2 border-top.
  await page.goto('components/drawer');
  await page.locator('[data-flavour-set="tailwind"]').first().click();
  const frame = page.locator('#drawer-indent-frame-tw');
  await frame.scrollIntoViewIfNeeded();
  const drawerTrigger = frame.getByRole('button', { name: 'Open drawer' });
  await expect(async () => {
    await drawerTrigger.click();
    await expect(frame.getByRole('dialog')).toBeVisible({ timeout: 1_000 });
  }).toPass({ timeout: 60_000 });

  const drawerGeometry = await frame.evaluate((root) => {
    const frameRect = root.getBoundingClientRect();
    const portal = root.querySelector('[data-base-ui-portal]')!;
    const backdrop = portal.children[0] as HTMLElement;
    const title = root.querySelector('h2')!;
    return {
      portalPos: getComputedStyle(portal).position,
      frameTop: frameRect.top,
      backdropTop: backdrop.getBoundingClientRect().top,
      backdropHeight: backdrop.getBoundingClientRect().height,
      titleBorderTopWidth: getComputedStyle(title).borderTopWidth,
    };
  });
  expect(drawerGeometry.portalPos).toBe('static');
  expect(Math.abs(drawerGeometry.backdropTop - drawerGeometry.frameTop)).toBeLessThan(2);
  expect(drawerGeometry.backdropHeight).toBeGreaterThan(200);
  expect(drawerGeometry.titleBorderTopWidth).toBe('0px');

  // Context Menu (Tailwind): right-clicking does not paint site.css's :focus-visible outline over outline-none.
  await page.goto('components/context-menu');
  await page.locator('[data-flavour-set="tailwind"]').first().click();
  const triggerArea = page.locator('.demo').first().locator('[data-flavour-panel="tailwind"] .demo-stage > *').first();
  await expect(async () => {
    await triggerArea.click({ button: 'right' });
    await expect(page.locator('[data-base-ui-portal] [role="menu"]').first()).toBeVisible({ timeout: 1_000 });
  }).toPass({ timeout: 60_000 });

  const popupOutline = await page.locator('[data-base-ui-portal] [role="menu"]').first().evaluate((el) => getComputedStyle(el).outlineStyle);
  expect(popupOutline).toBe('none');
});
