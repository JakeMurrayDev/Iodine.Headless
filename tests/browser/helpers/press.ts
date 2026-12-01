import type { Page } from '@playwright/test';

/**
 * Presses an element with a primary mouse button the moment a popup becomes visible: a `MutationObserver` waits for the
 * element `shown` names to be in the document and rendered (`checkVisibility()`, which counts a box at `opacity: 0`), then
 * dispatches the press's `pointerdown`, `mousedown`, `pointerup`, `mouseup` and `click` on the element `target` names (at
 * its centre), in the observer's callback. A popup's handles attach from C#'s `OnAfterRender` once its portal has moved,
 * so the press comes before any of them on both modes (FLT-DIS-01: Base UI's dismissal is armed in the open's commit).
 * Call it before the input that opens the popup; await the returned promise once that input is made.
 * @param page The page.
 * @param shown A selector for the popup (or the element whose visibility shows it).
 * @param target A selector for the element to press, resolved once `shown` is visible.
 * @returns The pressed element's test id, or its tag name, once the press is dispatched.
 */
export function pressWhenShown(page: Page, shown: string, target: string): Promise<string> {
  return page.evaluate(({ shown, target }) => new Promise<string>((resolve) => {
    const tryPress = (): boolean => {
      const popup = document.querySelector(shown);
      if (popup === null || !popup.checkVisibility()) {
        return false;
      }
      const element = document.querySelector(target) as HTMLElement | null;
      if (element === null) {
        return false;
      }
      const box = element.getBoundingClientRect();
      const init = {
        bubbles: true,
        cancelable: true,
        composed: true,
        button: 0,
        detail: 1,
        clientX: box.left + box.width / 2,
        clientY: box.top + box.height / 2,
      };
      element.dispatchEvent(new PointerEvent('pointerdown', { ...init, buttons: 1, pointerType: 'mouse', isPrimary: true }));
      element.dispatchEvent(new MouseEvent('mousedown', { ...init, buttons: 1 }));
      element.dispatchEvent(new PointerEvent('pointerup', { ...init, pointerType: 'mouse', isPrimary: true }));
      element.dispatchEvent(new MouseEvent('mouseup', init));
      element.dispatchEvent(new MouseEvent('click', init));
      resolve(element.dataset.testid ?? element.tagName.toLowerCase());
      return true;
    };
    const observer = new MutationObserver(() => {
      if (tryPress()) {
        observer.disconnect();
      }
    });
    observer.observe(document, { childList: true, subtree: true, attributes: true });
  }), { shown, target });
}
