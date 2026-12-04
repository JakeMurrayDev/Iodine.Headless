import { test, expect, delayCircuit, expectWithinLegs, legsFloor } from './helpers';
import { center, parkPointer } from './menu.helpers';
import { gotoPopupFixture } from './suites/popupFixture';

// ADR 01's row of 2026-11-25 (issue 367; design point 10-363a (1) of M6 track 10, chosen by the user 2026-11-25): a
// click-opened bar menu is visible, and cut out of its backdrop at insertion, before its popup takes its initial focus;
// in that window the trigger keeps the focus, and a blur of it closes the menu with `trigger-focus`. Measured on
// `menubar-root` at 0, 50 and 150 ms of one-way delay added to the Server circuit (`delayCircuit`, before the first
// navigation), and once on WebAssembly: the figure is the page's `performance.now()` from a `MutationObserver` seeing
// File's positioner enter the document to the popup's `focusin`, logged as a `figure` annotation. A coverage title (the
// base has the same window); the assertions are the floor the added delay puts under the legs and, at 150 ms, the ceiling
// of the eight the window takes (helpers/legs.ts; ADR 01 Amendments 2026-12-03), not the runner's speed (issue 114's rule).
//
// Issue 367 (design point 10-367a (1), chosen by the user 2026-11-27; ADR 01 Amendments 2026-11-27): the trigger's blur
// close in that window is held until the focus manager arms, so a press on the backdrop as soon as it covers the page
// closes the menu with `outside-press`, at the arm. The second figure is the page's `performance.now()` from that press's
// `pointerdown` to a `MutationObserver` seeing File's positioner leave the document, with whether the press came before
// the popup's `focusin` and the close's recorded reason. Its ceiling is asserted on a third figure, from File's positioner
// entering the document to its leaving it (ten legs at 150 ms): the press is polled for and so lands inside a leg, and the
// close waits for the popup's floating attach whenever the press came before it, so only the menu's insertion starts the
// path on a leg's boundary.
//
// Audit 2026-12-01 (test forensics F5, popup-floating F1): the session records a press made before the popup's floating
// handle attaches and judges it at the attach (ADR 01's row of 2026-11-24, withdrawn 2026-12-01), so the press is never
// lost, whenever the trigger's focus option arrives: the title asserts the close and its `outside-press` again (ea75efa9 had
// made them conditional, because the base lost the press when that option arrived after it). The run without added delay,
// whose base closes the menu too, is coverage.

const SERVER_DELAYS = [0, 50, 150] as const;

test.describe('Menubar: ADR 01 relaxation rows', () => {
  for (const delay of SERVER_DELAYS) {
    test(`a click-opened bar menu's popup takes its initial focus after the menu shows (${delay} ms added on Server)`, { tag: '@coverage' }, async ({ page, mode }) => {
      test.skip(mode !== 'server' && delay !== 0, 'WebAssembly has no circuit to delay; its title runs once.');
      if (mode === 'server' && delay > 0) {
        await delayCircuit(page, delay);
      }
      await parkPointer(page);
      await page.addInitScript(() => {
        const marks = window as unknown as { menubarShownAt?: number; menubarFocusedAt?: number };
        new MutationObserver(() => {
          if (marks.menubarShownAt === undefined && document.querySelector('[data-testid="file-menu"]') !== null) {
            marks.menubarShownAt = performance.now();
          }
        }).observe(document, { subtree: true, childList: true });
        document.addEventListener('focusin', (event) => {
          const target = event.target as Element;
          if (marks.menubarFocusedAt === undefined && target.getAttribute('role') === 'menu' && target.closest('[data-testid="file-menu"]') !== null) {
            marks.menubarFocusedAt = performance.now();
          }
        }, true);
      });
      await gotoPopupFixture(page, mode, 'menubar-root');
      await page.getByTestId('file-trigger').click();
      await expect(page.getByTestId('file-menu').getByRole('menu')).toBeFocused({ timeout: 10_000 });

      const ms = await page.evaluate(() => {
        const marks = window as unknown as { menubarShownAt: number; menubarFocusedAt: number };
        return Math.round(marks.menubarFocusedAt - marks.menubarShownAt);
      });
      test.info().annotations.push({ type: 'figure', description: `bar menu initial focus ${mode} +${delay} ${JSON.stringify({ ms })}` });
      expect(ms).toBeGreaterThanOrEqual(legsFloor(mode === 'server' ? delay : 0, 4));
      // Eight legs from the menu's insertion (traced at 150 ms, 2026-12-03): its batch's acknowledgement, the portal's import
      // and attach, their answers, an `interactions` attach, its answer, the next render with the popup's module imports and
      // its `interactions` attach, their answers, and the focus manager's attach, which takes the focus.
      if (mode === 'server') {
        expectWithinLegs(ms, delay, 8);
      }
    });
  }

  for (const delay of SERVER_DELAYS) {
    test(`a backdrop press before a click-opened bar menu's popup takes its initial focus the time to the menu's close (${delay} ms added on Server)`, { tag: delay === 0 ? ['@coverage'] : [] }, async ({ page, mode }) => {
      test.skip(mode !== 'server' && delay !== 0, 'WebAssembly has no circuit to delay; its title runs once.');
      if (mode === 'server' && delay > 0) {
        await delayCircuit(page, delay);
      }
      await parkPointer(page);
      await page.addInitScript(() => {
        const marks = window as unknown as { shownAt?: number; pressedAt?: number; pressedBeforeFocus?: boolean; closedAt?: number; focused?: boolean };
        let shown = false;
        new MutationObserver(() => {
          const present = document.querySelector('[data-testid="file-menu"]') !== null;
          if (present) {
            marks.shownAt ??= performance.now();
            shown = true;
          } else if (shown && marks.pressedAt !== undefined && marks.closedAt === undefined) {
            marks.closedAt = performance.now();
          }
        }).observe(document, { subtree: true, childList: true });
        document.addEventListener('focusin', (event) => {
          const target = event.target as Element;
          if (target.getAttribute('role') === 'menu' && target.closest('[data-testid="file-menu"]') !== null) {
            marks.focused = true;
          }
        }, true);
        document.addEventListener('pointerdown', (event) => {
          if (shown && marks.pressedAt === undefined && !(event.target as Element).closest('[data-testid="file-trigger"]')) {
            marks.pressedAt = performance.now();
            marks.pressedBeforeFocus = marks.focused !== true;
          }
        }, true);
      });
      const fixture = await gotoPopupFixture(page, mode, 'menubar-root');
      const before = await center(page.getByTestId('before'));
      await page.getByTestId('file-trigger').click();
      // The press lands on the backdrop as soon as it covers the page.
      const hit = () => page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.getAttribute('role') ?? '', before);
      await expect.poll(hit, { intervals: [5] }).toBe('presentation');
      await page.mouse.click(before.x, before.y);
      await expect(page.getByTestId('file-menu')).toHaveCount(0, { timeout: 10_000 });

      const marks = await page.evaluate(() => {
        const recorded = window as unknown as { shownAt?: number; pressedAt?: number; pressedBeforeFocus?: boolean; closedAt?: number };
        return {
          ms: recorded.closedAt === undefined || recorded.pressedAt === undefined ? null : Math.round(recorded.closedAt - recorded.pressedAt),
          sinceShown: recorded.closedAt === undefined || recorded.shownAt === undefined ? null : Math.round(recorded.closedAt - recorded.shownAt),
          beforeFocus: recorded.pressedBeforeFocus ?? null,
        };
      });
      const reason = ((await fixture.getAttribute('data-file-changes')) ?? '').split(' ').at(-1);
      const figure = { ...marks, reason };
      test.info().annotations.push({ type: 'figure', description: `bar menu backdrop press ${mode} +${delay} ${JSON.stringify(figure)}` });
      expect(reason).toBe('false:outside-press');
      expect(figure.ms).toBeGreaterThanOrEqual(legsFloor(mode === 'server' ? delay : 0, 2));
      // Ten legs from the menu's insertion (traced at 150 ms, 2026-12-03): the six of the title above to the popup's
      // `interactions` attach, whose floating handle judges the recorded press (ADR 04 Amendments 2026-12-01), the
      // `outside-press` request, C#'s close render, the exit's status reports and the render that removes the menu.
      if (mode === 'server') {
        expect(figure.sinceShown).not.toBeNull();
        expectWithinLegs(figure.sinceShown!, delay, 10, 'from the menu\'s insertion to its removal');
      }
    });
  }
});
