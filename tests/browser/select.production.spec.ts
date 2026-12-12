import { type Locator, type Page } from '@playwright/test';
import { expect, expectProduction, productionTest as test, type RenderMode } from './helpers';
import { gotoPopupFixture, settle, type PopupFixtureOptions } from './suites/popupFixture';

// SelectItem's keyboard activation on the production host (ADR 06 Amendments 2026-12-12): the fixture host published in
// Release, development warnings off. There an item with no consumer key handler has no button twin, and the `composite`
// module on its popup handles its Enter and Space (SelectItem.cs's registration; `handleDelegatedButtonKeyDown`), a path
// the Debug host, which attaches every twin, never takes. The titles are select-press.spec.ts's and select-nav.spec.ts's,
// on the same fixture cases, and a port title for SEL-KEY-09's Space, which the Debug host covers through the popup-list
// suite's "activates the highlighted item once with ${key}". Coverage titles: the base attached a twin in every build,
// so they pass there; their red is a planted fault in the delegated handler, quoted in the pull request.

const option = (page: Page, name: string): Locator => page.getByRole('option', { name, exact: true });

async function render(page: Page, mode: RenderMode, name: string, options: PopupFixtureOptions): Promise<Locator> {
  const fixture = await gotoPopupFixture(page, mode, name, options);
  await expectProduction(fixture);
  return fixture;
}

test.describe('<Select.Item /> on the production host', () => {
  // SEL-API-43, SEL-KEY-08: Enter on the focused trigger opens the list (SEL-KEY-03), then Enter on an item selects it.
  test('should select item when Enter key is pressed', { tag: '@coverage' }, async ({ page, mode }) => {
    await render(page, mode, 'select-press-item', { items: 'one|two', placeholder: '' });
    await page.getByTestId('trigger').focus();
    await page.keyboard.press('Enter');
    await expect(option(page, 'one')).toBeFocused();

    await page.keyboard.press('ArrowDown');
    await expect(option(page, 'two')).toBeFocused();
    await page.keyboard.press('Enter');

    await expect(page.getByTestId('value')).toHaveText('two');
  });

  // SEL-KEY-09: Space activates a focused item like Enter, outside a typeahead session.
  test('port: selects the highlighted item when Space is pressed', { tag: '@coverage' }, async ({ page, mode }) => {
    const fixture = await render(page, mode, 'select-press-item', { items: 'one|two', placeholder: '' });
    await page.getByTestId('trigger').focus();
    await page.keyboard.press('Enter');
    await expect(option(page, 'one')).toBeFocused();

    await page.keyboard.press('ArrowDown');
    await expect(option(page, 'two')).toBeFocused();
    await page.keyboard.press(' ');

    await expect(page.getByTestId('value')).toHaveText('two');
    await expect(page.getByRole('listbox')).toHaveCount(0);
    await settle(fixture);
    await expect(fixture).toHaveAttribute('data-value-changes', 'two:item-press');
  });

  // SEL-KEY-04, SEL-KEY-09, SEL-STA-32: the Space that extends the typeahead buffer activates nothing.
  test('does not trigger selection when Space is pressed during text navigation', { tag: '@coverage' }, async ({ page, mode }) => {
    const fixture = await render(page, mode, 'select-nav-typeahead', { case: 'space-text' });
    const options = page.getByRole('option');
    await expect(options).toHaveCount(2);
    await options.first().focus();

    await page.keyboard.type('Item T');

    await expect(options.nth(1)).toBeFocused();
    await settle(fixture);
    await expect(fixture).toHaveAttribute('data-item-clicks', '');
    await expect(fixture).toHaveAttribute('data-value-changes', '');
  });
});
