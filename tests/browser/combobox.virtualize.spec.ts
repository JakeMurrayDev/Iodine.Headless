import { expect, test } from './helpers';
import { center, gotoCombobox, recorded } from './combobox.helpers';
import { settle } from './suites/popupFixture';

// Issue 29 (ADR 14's ADR 16 item, Amendments 2026-11-03; design point 1 (a); CMB-API-22), M5 track 10: Combobox's `virtualized`
// path with Blazor's `Virtualize` on both render modes, on the `combobox-virtualize` fixture
// (tests/Iodine.Headless.Blazor.Fixtures.Client/Combobox/L4/ComboboxVirtualizeL4Fixture.razor): 1,000 items, a window rendered by
// `Virtualize` over the consumer's filtered items, each an Item without `Index`, and the consumer's reveal through
// `ScrollToItemAsync` driven by `OnItemHighlighted`.

test('Combobox virtualized with Blazor Virtualize: keyboard across the window, the reveal, a selection and the form value', async ({ page, mode }, testInfo) => {
  const fixture = await gotoCombobox(page, mode, 'combobox-virtualize');
  const field = page.getByTestId('input');
  const list = page.getByTestId('list');

  await field.click();
  await expect(page.getByRole('listbox')).toBeVisible();
  await center(page.getByRole('listbox'));
  const windowSize = await page.getByRole('option').count();
  expect(windowSize).toBeLessThan(40);

  // Keyboard navigation past the rendered window: every ArrowDown moves the highlight one item, and the consumer reveals it.
  const target = windowSize + 10;
  const started = Date.now();
  for (let step = 0; step <= target; step += 1) {
    await page.keyboard.press('ArrowDown');
  }

  const label = `item ${String(target).padStart(3, '0')}`;
  const revealed = page.getByRole('option', { name: label, exact: true });
  await expect(revealed).toHaveAttribute('data-highlighted', '');
  const lag = Date.now() - started;
  await expect(field).toHaveAttribute('aria-activedescendant', (await revealed.getAttribute('id'))!);
  expect(await list.evaluate((element) => element.scrollTop)).toBeGreaterThan(0);
  // OnItemHighlighted runs for every key, in key order, as Base UI calls onItemHighlighted on every keyboard move (the
  // reveals' starts: 0 to the target, each once). A key that reaches an item the list has not registered yet (the
  // virtualized window catching up, issue 261) is reported with the others once the registry has caught up (ADR 04
  // Amendments 2026-12-03), a round trip or so after the barrier on Server, so the sequence is awaited. The consumer's
  // reveal awaits Virtualize's ScrollToItemAsync, which completes once the scroll has converged; it is awaited as the
  // consumer's work, not taken as done at the barrier (under load the read at the barrier found the reveal of 28, and that
  // of 29 a moment later).
  await settle(fixture);
  await expect.poll(async () => recorded(fixture, 'data-reveal-starts')).toEqual(Array.from({ length: target + 1 }, (_, index) => String(index)));
  await expect.poll(async () => (await recorded(fixture, 'data-reveals')).at(-1)).toBe(String(target));
  // Server's reveal lag: each reveal is a round trip after its key, recorded rather than bounded.
  testInfo.annotations.push({ type: 'reveal-lag-ms', description: `${mode}: ${lag} ms for ${target + 1} keys` });

  await page.keyboard.press('Enter');
  await expect(field).toHaveValue(label);
  await expect(page.getByRole('listbox')).toHaveCount(0);
  await expect(page.locator('input[name="fruit"]')).toHaveValue(label);
});

// Issue 29's per-keystroke allocation budget at 1,000 items, on the runtime of each mode (ADR 16 rule 7; the brief's
// Deliverable 14): the fixture types into the store directly, the least of five after a warm-up, around
// GC.GetAllocatedBytesForCurrentThread; Server is CoreCLR, WebAssembly the interpreter. It counts the store's handling of
// the keystroke (the filter, the commit, the notifications); the render it queues follows the handler and is the L2
// budget's (ComboboxAllocationBudgetTests, CoreCLR). First measurement 2026-11-11 (arm64, local): 7320 bytes on Server and
// 6504 on WebAssembly in each of four runs, plus 112. The figures only tighten.
const KEYSTROKE_BUDGET: Record<string, number> = { server: 7432, wasm: 6616 };

test('Combobox virtualized: stays within the per-keystroke allocation budget at 1,000 items', async ({ page, mode }) => {
  const fixture = await gotoCombobox(page, mode, 'combobox-virtualize');
  await page.getByTestId('input').click();
  await expect(page.getByRole('listbox')).toBeVisible();

  await page.getByTestId('measure-keystroke').click();
  await expect.poll(async () => (await recorded(fixture, 'data-keystroke-bytes')).length).toBe(1);
  const bytes = Number((await recorded(fixture, 'data-keystroke-bytes'))[0]);
  test.info().annotations.push({ type: 'keystroke-bytes', description: `${mode}: ${bytes}` });
  expect(bytes).toBeLessThanOrEqual(KEYSTROKE_BUDGET[mode]!);
});
