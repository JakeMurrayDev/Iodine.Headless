import { expect, test } from './helpers';
import { center, gotoCombobox, recorded } from './combobox.helpers';

// CMB-FRM-05's "prop: validationMode=onSubmit" (ComboboxRoot.test.tsx, describe 'Field'; M5 track 10, issue 174; ported by
// session S): Base UI's title verbatim, at L4 on both render modes, on the `combobox-form` fixture
// (tests/Iodine.Headless.Blazor.Fixtures.Client/Combobox/L4/ComboboxFormL4Fixture.razor). Its steps are keyboard navigation through
// the list and the Clear's focus return, which bUnit cannot drive.

test.describe('<Combobox.Root />', () => {
  test.describe('Field', () => {
    // CMB-FRM-05
    test('prop: validationMode=onSubmit', async ({ page, mode }) => {
      await gotoCombobox(page, mode, 'combobox-form');
      const input = page.getByTestId('input');
      await expect(input).not.toHaveAttribute('aria-invalid');

      await page.getByText('submit').click();
      await expect(input).toHaveAttribute('aria-invalid', 'true');

      await input.click();
      // On Server the open lands a round trip after the click: the keys wait for the positioned list, as the other keyboard
      // titles do.
      await expect(page.getByRole('listbox')).toBeVisible();
      await center(page.getByRole('listbox'));

      await page.keyboard.press('ArrowDown');
      await page.keyboard.press('ArrowDown');
      await page.keyboard.press('Enter');

      await expect(input).not.toHaveAttribute('aria-invalid');

      const clear = page.getByTestId('clear');
      await clear.click();

      await expect(input).toBeFocused();
      await page.keyboard.press('Tab');

      await expect(input).toHaveAttribute('aria-invalid', 'true');
    });
  });

  // CMB-EVT-11, CMB-STA-32 at L4 (audit F1, 2026-12-01): the rendered labels exist only in the browser, where the `composite`
  // module resolves each item's text. Base UI's `fireEvent.change` on the hidden input is the same event in the page: the
  // browser's autofill writes the value and fires `change`.
  test.describe('browser autofill by rendered label', () => {
    for (const items of [false, true]) {
      test(`port: matches browser autofill against an item rendered label (items prop: ${items})`, async ({ page, mode }) => {
        const fixture = await gotoCombobox(page, mode, 'combobox-form', { case: 'autofill', items });
        const hidden = page.locator('input[name="country"]');
        await expect(hidden).toHaveCount(1);

        await hidden.evaluate((element) => {
          (element as HTMLInputElement).value = 'canada';
          element.dispatchEvent(new Event('change', { bubbles: true }));
        });

        await expect.poll(() => recorded(fixture, 'data-value-changes')).toEqual(['CA:none']);
        await page.getByTestId('input').click();
        await expect(page.getByRole('option', { name: 'Canada' })).toHaveAttribute('aria-selected', 'true');
      });
    }
  });
});
