import { test, expect, delayCircuit, expectWithinLegs, legsFloor, type Page, type RenderMode } from './helpers';
import { gotoCombobox } from './combobox.helpers';

// ADR 01's row of 2026-11-24 (issue 247, design point 10c-4 (b) of M6 track 10, chosen by the user 2026-11-24): a Tab
// that leaves the input before a typed reopen's focus-manager handle attaches is noted by the combobox input's module and
// replayed when the handle attaches, so the close lands later than a Tab after the attach would. Measured on
// `autocomplete-root` at 0, 50 and 150 ms of one-way delay added to the Server circuit (`delayCircuit`, before the first
// navigation), and once on WebAssembly. The Tab is pressed in the page as soon as the reopened list enters the document;
// the figure is the page's `performance.now()` from that Tab to a `MutationObserver` seeing the list leave, logged as a
// `figure` annotation. The assertions are the floor the added delay puts under the legs and, at 150 ms, the ceiling of the
// documented eight (helpers/legs.ts; ADR 01 Amendments 2026-12-03), not the runner's speed (issue 114's rule).

const SERVER_DELAYS = [0, 50, 150] as const;

function perDelay(title: string, body: (args: { page: Page; mode: RenderMode; delay: number }) => Promise<void>): void {
  for (const delay of SERVER_DELAYS) {
    test(`${title} (${delay} ms added on Server)`, async ({ page, mode }) => {
      test.skip(mode !== 'server' && delay !== 0, 'WebAssembly has no circuit to delay; its title runs once.');
      if (mode === 'server' && delay > 0) {
        await delayCircuit(page, delay);
      }
      await body({ page, mode, delay });
    });
  }
}

test.describe('Autocomplete: ADR 01 relaxation rows', () => {
  perDelay('a Tab right after a typed reopen closes the list once the focus manager attaches', async ({ page, mode, delay }) => {
    await gotoCombobox(page, mode, 'autocomplete-root', {});
    const input = page.getByTestId('input');
    await input.click();
    await input.pressSequentially('a');
    await expect(page.getByRole('option')).toHaveCount(2);
    await input.press('ArrowDown');
    await expect(page.getByTestId('item-apple')).toHaveAttribute('data-highlighted', '');
    await input.press('Enter');
    await expect(page.getByRole('listbox')).toHaveCount(0);

    const timed = page.evaluate(() => new Promise<number>((resolve) => {
      let tabAt = -1;
      const observer = new MutationObserver(() => {
        const list = document.querySelector('[role="listbox"]');
        if (tabAt < 0 && list !== null) {
          tabAt = performance.now();
          // The Tab's focus move: the next tabbable after the input takes focus.
          const tabbables = [...document.querySelectorAll<HTMLElement>('input, button, [tabindex="0"]')].filter((element) => !element.hasAttribute('disabled'));
          const input = document.querySelector<HTMLElement>('[data-testid="input"]')!;
          tabbables[tabbables.indexOf(input) + 1]?.focus();
        } else if (tabAt >= 0 && list === null) {
          observer.disconnect();
          resolve(performance.now() - tabAt);
        }
      });
      observer.observe(document.body, { childList: true, subtree: true });
    }));
    await input.press('Backspace');
    const ms = Math.round(await timed);
    test.info().annotations.push({ type: 'figure', description: `typed-reopen tab close ${mode} +${delay} ${JSON.stringify({ ms })}` });
    expect(ms).toBeGreaterThanOrEqual(mode === 'server' ? legsFloor(delay, 2) : 0);
    // Eight legs from the list's insertion (traced at 150 ms, 2026-12-03): its batch's acknowledgement, the portal's attach and
    // its answer, the popup's handles' attach, the focus manager's replayed `OnFocusOutClose`, C#'s close render, the exit's
    // status reports and the render that removes the list. 1,254–1,276 ms at 150 ms one way.
    if (mode === 'server') {
      expectWithinLegs(ms, delay, 8);
    }
  });
});
