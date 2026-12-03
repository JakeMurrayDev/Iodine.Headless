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
});
