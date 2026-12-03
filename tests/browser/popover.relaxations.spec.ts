import { test, expect, delayCircuit, expectWithinLegs, legsFloor, pressWhenShown, type Page, type RenderMode } from './helpers';
import { gotoPopupFixture } from './suites/popupFixture';

// ADR 01's row "a press before the floating attach is judged at the attach" (2026-11-24, amended 2026-12-01; issue 268,
// audit 2026-12-01 popup-floating F1): the session records a press made before the popup's floating handle attaches and
// judges it once that handle attaches, so the close of a press outside a popup that has just shown waits for the attach.
// Measured on `popover-root` (a non-modal popover) at 0, 50 and 150 ms of one-way delay added to the Server circuit
// (`delayCircuit`, before the first navigation), and once on WebAssembly: the page presses the `outside` button the
// moment the popup is rendered visible (`pressWhenShown`, a `MutationObserver`), and the figure is the page's
// `performance.now()` from that press to a `MutationObserver` seeing the popup leave the document, logged as a `figure`
// annotation. The assertions are the close and its reason, and the floor the added delay puts under the legs between the
// press and the close (the move's answer, the attach, the close request and its render: four), and at 150 ms the ceiling of
// the six the path crosses (helpers/legs.ts; ADR 01 Amendments 2026-12-03), not the runner's speed (issue 114's rule).
// Until 2026-12-01 the title measured the arming window itself ("outside press arms once the floating handle attaches
// after the open"), in which a press was dropped.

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

test.describe('Popover: ADR 01 relaxation rows', () => {
  perDelay('a press outside a popover as it shows closes it at the floating attach', async ({ page, mode, delay }) => {
    const fixture = await gotoPopupFixture(page, mode, 'popover-root', { outside: 'after' });

    const closed = page.evaluate(() => new Promise<number>((resolve) => {
      let shown = false;
      const observer = new MutationObserver(() => {
        const present = document.querySelector('[data-testid="popover-popup"]') !== null;
        if (present) {
          shown = true;
        } else if (shown) {
          observer.disconnect();
          resolve(performance.now());
        }
      });
      observer.observe(document.body, { childList: true, subtree: true });
    }));
    const pressed = pressWhenShown(page, '[data-testid="popover-popup"]', '[data-testid="outside"]');
    await page.getByTestId('trigger').click();
    const pressedAt = (await pressed).at;
    const closedAt = await closed;

    const ms = Math.round(closedAt - pressedAt);
    test.info().annotations.push({ type: 'figure', description: `outside press before the attach ${mode} +${delay} ${JSON.stringify({ ms })}` });
    await expect(fixture).toHaveAttribute('data-open-changes', 'true:trigger-press false:outside-press');
    expect(ms).toBeGreaterThanOrEqual(mode === 'server' ? legsFloor(delay, 4) : 0);
    // Six legs from the press, which comes as the portal's attach shows the popup (traced at 150 ms, 2026-12-03): that
    // attach's answer, the popup's handles' attach (the floating handle judges the recorded press), the `outside-press`
    // request, C#'s close render, the exit's status reports and the render that removes the popup. 941–948 ms at 150 ms.
    if (mode === 'server') {
      expectWithinLegs(ms, delay, 6);
    }
  });

  // ADR 01's issue-247 row, generalized 2026-12-03 to every trigger anchor (the independent review's item 3; ADR 04
  // Amendments 2026-12-03): a focus move out of the trigger before the popup's focus manager attaches is noted by the
  // trigger's `interactions` handle and replayed by the focus manager at its attach, so the popover closes with focus-out
  // there and the focus stays where it moved; Base UI closes in the microtask after the focus-out. The page moves the focus
  // to `outside-target` in the open's batch (`aria-expanded`), and the figure runs to the popup leaving the document.
  perDelay('a focus move out of the trigger before the focus manager attaches closes the popover at the attach', async ({ page, mode, delay }) => {
    const fixture = await gotoPopupFixture(page, mode, 'popover-focus', { popupInputs: true });

    const measured = page.evaluate(() => new Promise<number>((resolve) => {
      const trigger = document.querySelector('[data-fixture="popover-focus"] [aria-haspopup]') as HTMLElement;
      let moved = 0;
      let shown = false;
      const observer = new MutationObserver(() => {
        shown ||= document.querySelector('[data-testid="popup"]') !== null;
        if (moved === 0 && trigger.getAttribute('aria-expanded') === 'true') {
          (document.querySelector('[data-testid="outside-target"]') as HTMLElement).focus();
          moved = performance.now();
        }
        if (moved !== 0 && shown && document.querySelector('[data-testid="popup"]') === null) {
          observer.disconnect();
          resolve(performance.now() - moved);
        }
      });
      observer.observe(document, { childList: true, subtree: true, attributes: true });
    }));
    await page.getByRole('button', { name: 'Open' }).click();
    const ms = Math.round(await measured);

    test.info().annotations.push({ type: 'figure', description: `anchor focus-out before the focus manager attach ${mode} +${delay} ${JSON.stringify({ ms })}` });
    await expect(page.getByTestId('outside-target')).toBeFocused();
    await expect(fixture).toHaveAttribute('data-open-changes', 'true:trigger-press false:focus-out');
    // At least six legs from the move: the open's acknowledgement, the `portal` attach and its answer, the focus manager's
    // attach (which replays the noted focus-out), the `OnFocusOutClose` request and C#'s close render. Traced at 150 ms
    // (2026-12-03), twelve: the page's sends came at 149, 467, 779, 1,087 and 1,417 ms (one leg, then four round trips
    // of the popup's handles' attach chain), `OnFocusOutClose` at 1,420, the close render at 1,726 and the removal at
    // 1,888. 1,859–1,867 ms at 150 ms, 653–679 at 50, 15–102 at 0.
    expect(ms).toBeGreaterThanOrEqual(mode === 'server' ? legsFloor(delay, 6) : 0);
    if (mode === 'server') {
      expectWithinLegs(ms, delay, 12);
    }
  });
});
