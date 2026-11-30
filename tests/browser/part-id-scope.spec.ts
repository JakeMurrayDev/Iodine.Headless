import { expect, test, type Page } from './helpers';

// Issue 90 (design point 10-90a, chosen by the user 2026-11-30): `PartIdGenerator` numbers ids and tokens per runtime, so a
// page with a Server island and a WebAssembly island drew the same `base-ui-<n>` in both: duplicate element ids, and the
// same session token keying the `interactions` module's page-wide session map, which one module instance serves to both
// runtimes. The host's `/mixed-islands` page renders one non-modal Popover per runtime. The page mixes both render modes
// itself, so its titles run once, in the `wasm` project (after the WebAssembly warm-up).

async function gotoMixedIslands(page: Page): Promise<void> {
  await page.goto('/mixed-islands');
  for (const island of ['server', 'wasm']) {
    await expect(page.locator(`[data-fixture="mixed-islands"][data-island="${island}"]`)).toHaveAttribute('data-interactive', 'true');
  }
}

const openChanges = (page: Page, island: string) =>
  page.locator(`[data-fixture="mixed-islands"][data-island="${island}"]`).getAttribute('data-open-changes');

test.describe('mixed render-mode islands on one page', () => {
  test.beforeEach(({ mode }) => {
    test.skip(mode !== 'wasm', 'the page mixes both render modes; it runs once');
  });

  test('port: a Server island and a WebAssembly island draw no generated id twice', async ({ page }) => {
    await gotoMixedIslands(page);
    await page.getByTestId('trigger-server').click();
    await expect(page.getByTestId('popup-server')).toBeVisible();

    const duplicates = await page.evaluate(() => {
      const counts = new Map<string, number>();
      for (const element of document.querySelectorAll('[id^="base-ui-"]')) {
        counts.set(element.id, (counts.get(element.id) ?? 0) + 1);
      }
      return [...counts].filter(([, count]) => count > 1).map(([id]) => id);
    });

    expect(duplicates).toEqual([]);
  });

  // On `main` the Server popover reported `false:trigger-press` and the WebAssembly popover stayed open: both islands'
  // roots joined the session the token `base-ui-2` names.
  test("port: with the WebAssembly island's popover open, a press on the Server island's trigger opens its popover and closes the other as an outside press", async ({ page }) => {
    await gotoMixedIslands(page);
    await page.getByTestId('trigger-wasm').click();
    await expect(page.getByTestId('popup-wasm')).toBeVisible();

    await page.getByTestId('trigger-server').click();

    await expect(page.getByTestId('popup-server')).toBeVisible();
    await expect(page.getByTestId('popup-wasm')).toHaveCount(0);
    await expect.poll(() => openChanges(page, 'server')).toBe('true:trigger-press');
    await expect.poll(() => openChanges(page, 'wasm')).toBe('true:trigger-press false:outside-press');
  });
});
