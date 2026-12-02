import { type Page } from '@playwright/test';
import { delayCircuit, expect, type RenderMode } from '../helpers';
import { gotoPopupFixture } from './popupFixture';

// DLG-KEY-04 and the floating tree's FLT-KEY-02 (added 2026-12-02): Escape pressed twice in a row over a popup nested in
// a dialog-family popup, on the `dialog-nested` fixture. Base UI closes the nested popup on the first and the parent on the
// second: React flushes the first keydown's close, so the parent's dismissal no longer counts the nested popup, as its
// topmost gate (`useDialogRoot.ts:28,84`) or as an open child in the tree, when the second arrives. On Server the
// nested popup's close is a round trip away; the second Escape comes inside it.

/** A dialog-family popup that holds the nested one. */
export type NestedEscapeOuter = 'dialog' | 'drawer';

/** The popup nested in it. */
export type NestedEscapeInner = 'dialog' | 'alert-dialog' | 'drawer' | 'popover' | 'menu';

/** The one-way delay on the circuit, on Server. */
export const NESTED_ESCAPE_DELAY = 75;

/** The time between the two Escape presses. */
export const NESTED_ESCAPE_GAP = 20;

interface EscapeSeen {
  prevented: boolean;
  reachedWindow: boolean;
}

/**
 * Opens the `dialog-nested` fixture with both popups open (the circuit delayed 75 ms each way on Server), presses Escape,
 * then Escape again 20 ms later, and asserts that the first closed the nested popup and the second the outer one, each
 * keydown prevented and kept from the window, as Base UI's dismissal stops it.
 */
export async function expectEscapeTwiceClosesBoth(page: Page, mode: RenderMode, outer: NestedEscapeOuter, inner: NestedEscapeInner): Promise<void> {
  if (mode === 'server') {
    await delayCircuit(page, NESTED_ESCAPE_DELAY);
  }
  const fixture = await gotoPopupFixture(page, mode, 'dialog-nested', { outer, inner });
  await expect(fixture).toHaveAttribute('data-popups-attached', 'true');
  await expect(page.getByTestId('inner-popup')).toBeVisible();
  await expect(page.getByTestId('outer-popup')).toBeVisible();

  // What the page saw of each Escape keydown once its dispatch returned: a capture listener on the window runs first and
  // reads `defaultPrevented` from a later task; a bubbling one hears only a keydown nothing stopped.
  await page.evaluate(() => {
    const seen: EscapeSeen[] = [];
    (window as unknown as { escapesSeen: EscapeSeen[] }).escapesSeen = seen;
    window.addEventListener(
      'keydown',
      (event) => {
        if (event.key === 'Escape') {
          const entry = { prevented: false, reachedWindow: false };
          seen.push(entry);
          setTimeout(() => {
            entry.prevented = event.defaultPrevented;
          }, 0);
        }
      },
      true,
    );
    window.addEventListener('keydown', (event) => {
      if (event.key === 'Escape') {
        seen[seen.length - 1]!.reachedWindow = true;
      }
    });
  });

  await page.keyboard.press('Escape');
  await page.waitForTimeout(NESTED_ESCAPE_GAP);
  await page.keyboard.press('Escape');

  await expect(page.getByTestId('inner-popup')).toHaveCount(0);
  await expect(page.getByTestId('outer-popup')).toHaveCount(0);
  await expect(fixture).toHaveAttribute('data-inner-changes', 'false:escape-key');
  await expect(fixture).toHaveAttribute('data-outer-changes', 'false:escape-key');
  await expect
    .poll(() => page.evaluate(() => (window as unknown as { escapesSeen: EscapeSeen[] }).escapesSeen))
    .toEqual([
      { prevented: true, reachedWindow: false },
      { prevented: true, reachedWindow: false },
    ]);
}
