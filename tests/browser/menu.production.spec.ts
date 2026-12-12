import { type Locator } from '@playwright/test';
import { expect, expectProduction, productionTest as test, type Page, type RenderMode } from './helpers';
import { parkPointer, recorded } from './menu.helpers';
import { gotoPopupFixture, openChanges, settle, type PopupFixtureOptions } from './suites/popupFixture';

// The menu items' keyboard activation on the production host (ADR 06 Amendments 2026-12-12): the fixture host published
// in Release, development warnings off. There an item with no consumer key handler has no button twin, and the
// `composite` module on its popup handles its Enter and Space (MenuItemBehavior.cs's Register;
// `handleDelegatedButtonKeyDown`), a path the Debug host, which attaches every twin, never takes. The titles are
// menu.root.spec.ts's and menu.parts.spec.ts's, on the same `menu-root` cases with contained triggers. Coverage titles: the
// base attached a twin in every build, so they pass there; their red is a planted fault in the delegated handler, quoted
// in the pull request.

async function render(page: Page, mode: RenderMode, options: PopupFixtureOptions = {}): Promise<Locator> {
  await parkPointer(page);
  const fixture = await gotoPopupFixture(page, mode, 'menu-root', options);
  await expectProduction(fixture);
  return fixture;
}

/** Renders a menu that starts open and waits until its popup attached, so a first key or focus has a list to reach. */
async function renderOpen(page: Page, mode: RenderMode, options: PopupFixtureOptions = {}): Promise<Locator> {
  const fixture = await render(page, mode, { open: true, ...options });
  await expect(fixture).toHaveAttribute('data-popup-attached', 'true');
  return fixture;
}

function item(page: Page, name: string): Locator {
  return page.getByRole('menuitem', { name, exact: true });
}

function trigger(page: Page): Locator {
  return page.getByTestId('trigger');
}

function popup(page: Page): Locator {
  return page.getByTestId('menu');
}

test.describe('<Menu.Item /> on the production host', () => {
  test('closes with a `detail === 0` click event on keyboard item activation', { tag: '@coverage' }, async ({ page, mode }) => {
    const fixture = await render(page, mode);
    await trigger(page).focus();
    await page.keyboard.press('Enter');
    await expect(page.getByTestId('item-1')).toBeFocused();

    await page.keyboard.press('Enter');

    await expect(trigger(page)).toHaveAttribute('aria-expanded', 'false');
    expect((await openChanges(fixture)).at(-1)).toBe('false:item-press');
    await expect(fixture).toHaveAttribute('data-item-clicks', 'Item 1:0');
  });

  test('does not trigger the onClick event when Space is pressed during text navigation', { tag: '@coverage' }, async ({ page, mode }) => {
    const fixture = await renderOpen(page, mode, { content: 'items', items: 'Item One|Item Two|Item Three' });
    await item(page, 'Item One').focus();

    await page.keyboard.type('Item T');

    await expect(item(page, 'Item Two')).toBeFocused();
    await settle(fixture);
    await expect(fixture).toHaveAttribute('data-item-clicks', '');
  });

  test('port: a focused disabled item ignores Enter and Space, and the menu stays open', { tag: '@coverage' }, async ({ page, mode }) => {
    const fixture = await render(page, mode);
    await trigger(page).focus();
    await page.keyboard.press('Enter');
    await expect(page.getByTestId('item-1')).toBeFocused();
    await page.keyboard.press('ArrowDown');
    await page.keyboard.press('ArrowDown');
    await expect(page.getByTestId('item-3')).toBeFocused();

    await page.keyboard.press('Enter');
    await page.keyboard.press(' ');
    await settle(fixture);
    await expect(popup(page)).toBeVisible();
    await expect(page.getByTestId('item-3')).toBeFocused();

    await page.keyboard.press('ArrowUp');
    await expect(page.getByTestId('item-2')).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(popup(page)).toHaveCount(0);
    expect((await recorded(fixture, 'data-item-clicks', '|')).map((entry) => entry.split(':')[0])).toEqual(['Item 2']);
  });
});

test.describe('<Menu.CheckboxItem /> on the production host', () => {
  function checkbox(page: Page): Locator {
    return page.getByRole('menuitemcheckbox');
  }

  test('toggles the checked state when Space is pressed', { tag: '@coverage' }, async ({ page, mode }) => {
    await render(page, mode, { content: 'checkbox', items: 'Item' });
    await trigger(page).focus();
    await page.keyboard.press('ArrowDown');
    await expect(checkbox(page)).toBeFocused();

    await page.keyboard.press('Space');
    await expect(checkbox(page)).toHaveAttribute('data-checked', '');

    await page.keyboard.press('Space');
    await expect(checkbox(page)).toHaveAttribute('data-unchecked', '');
  });

  test('toggles the checked state when Enter is pressed', { tag: '@coverage' }, async ({ page, mode }) => {
    await render(page, mode, { content: 'checkbox', items: 'Item' });
    await trigger(page).focus();
    await page.keyboard.press('ArrowDown');
    await expect(checkbox(page)).toBeFocused();

    await page.keyboard.press('Enter');

    await expect(checkbox(page)).toHaveAttribute('data-checked', '');
  });
});

test.describe('<Menu.LinkItem /> on the production host', () => {
  // menu.parts.spec.ts's title: the delegated handler leaves a link's Enter to the browser and clicks it on Space.
  test('react-router <Link> activates with Enter and Space', { tag: '@coverage' }, async ({ page, mode }) => {
    await renderOpen(page, mode, { content: 'link', items: 'link 1|link 2' });

    await item(page, 'link 2').focus();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/#link-2$/);

    await item(page, 'link 1').focus();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/#link-1$/);

    await item(page, 'link 2').focus();
    await page.keyboard.press('Space');
    await expect(page).toHaveURL(/#link-2$/);

    await item(page, 'link 1').focus();
    await page.keyboard.press('Space');
    await expect(page).toHaveURL(/#link-1$/);
  });
});
