import { type Locator } from '@playwright/test';
import { expect, expectProduction, fixtureUrl, productionTest as test, type Page, type RenderMode } from './helpers';

// TabsTab's keyboard activation on the production host (ADR 06 Amendments 2026-12-12): the fixture host published in
// Release, development warnings off. There a tab with no consumer key handler has no button twin, and the `composite`
// module on its list handles its Enter and Space (TabsTab.cs's OnParametersSet; `handleDelegatedButtonKeyDown`), a path
// the Debug host, which attaches every twin, never takes. The titles are tabs.spec.ts's, on the same fixture cases.
// Coverage titles: the base attached a twin in every build, so they pass there; their red is a planted fault in the
// delegated handler, quoted in the pull request.

/** Opens the `tabs-activation` fixture on the production host and waits until its behaviours are attached. */
async function gotoTabs(page: Page, mode: RenderMode): Promise<Locator> {
  await page.goto(fixtureUrl(mode, 'tabs-activation'), { waitUntil: 'commit' });
  await page.locator('html[data-iodine-started]').waitFor({ state: 'attached' });
  await page.locator('[data-fixture="tabs-activation"][data-interactive="true"]').first().waitFor({ state: 'attached' });
  const fixture = page.locator('[data-fixture="tabs-activation"]');
  await expect(fixture).toHaveAttribute('data-attached', 'true');
  await expectProduction(fixture);
  return fixture;
}

function tabsCase(fixture: Locator, name: string) {
  const container = fixture.locator(`[data-case="${name}"]`);
  return { tab: (value: string | number) => container.locator(`[data-tab="${value}"]`) };
}

/** Moves focus as a script does, without a pointer. */
async function focus(element: Locator): Promise<void> {
  await element.evaluate((node) => (node as HTMLElement).focus());
}

test.describe('<Tabs.Tab /> on the production host', () => {
  test.describe('keyboard activation', () => {
    for (const [label, key] of [
      ['Enter', 'Enter'],
      ['Space', ' '],
    ] as const) {
      test(`activates the focused tab with ${label} when \`activateOnFocus\` is false`, { tag: '@coverage' }, async ({ page, mode }) => {
        const fixture = await gotoTabs(page, mode);
        const { tab } = tabsCase(fixture, 'keys');

        await focus(tab(0));
        await page.keyboard.press('ArrowRight');
        await expect(tab(1)).toBeFocused();
        await expect(tab(1)).toHaveAttribute('aria-selected', 'false');

        await page.keyboard.press(key);

        await expect(tab(1)).toHaveAttribute('aria-selected', 'true');
        await expect(tab(0)).toHaveAttribute('aria-selected', 'false');
      });
    }
  });

  // tabs.spec.ts's port title: the delegated handler leaves an anchor's Enter to the link and clicks it on Space.
  test('port: an `<a href>` substitute keeps its href and is activated by Space and by Enter', { tag: '@coverage' }, async ({ page, mode }) => {
    const fixture = await gotoTabs(page, mode);
    const { tab } = tabsCase(fixture, 'anchor');
    await expect(tab('overview')).toHaveAttribute('href', /#overview$/);

    await focus(tab('overview'));
    await page.keyboard.press('ArrowRight');
    await expect(tab('details')).toBeFocused();
    await page.keyboard.press(' ');
    await expect(tab('details')).toHaveAttribute('aria-selected', 'true');

    await page.keyboard.press('ArrowLeft');
    await expect(tab('overview')).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(tab('overview')).toHaveAttribute('aria-selected', 'true');
    expect(new URL(page.url()).hash).toBe('#overview');
  });
});
