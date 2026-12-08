import { type Locator, type Page, type Route } from '@playwright/test';
import type { RenderMode } from './test';

/** The attribute every fixture container renders (ADR 06 §2). */
export const Fixture = {
  container: (name: string) => `[data-fixture="${name}"]`,
  interactive: (name: string) => `[data-fixture="${name}"][data-interactive="true"]`,
  started: 'html[data-iodine-started]',
} as const;

export function fixtureUrl(mode: RenderMode, name: string): string {
  return `/${mode}/${name}`;
}

/**
 * Navigates to a fixture and waits for both readiness markers: `data-iodine-started` on `<html>` (set by the host's
 * JS initializer in `afterWebStarted`) and `data-interactive="true"` on the fixture container. Never waits for
 * `networkidle` (Blazor Server's SignalR connection is never idle) and never sleeps (ADR 06 §2).
 * Returns the container locator (every root of the fixture when it renders more than one).
 */
export async function gotoFixture(page: Page, mode: RenderMode, name: string): Promise<Locator> {
  await page.goto(fixtureUrl(mode, name), { waitUntil: 'commit' });
  await page.locator(Fixture.started).waitFor({ state: 'attached' });
  const container = page.locator(Fixture.container(name));
  await page.locator(Fixture.interactive(name)).first().waitFor({ state: 'attached' });
  return container;
}

/** A module whose download a title holds (`stallModule`). */
export interface ModuleStall {
  /** How many requests for the module the page made. */
  hits(): number;
  /** Lets the held requests and every later one through. */
  release(): Promise<void>;
}

/**
 * Holds the page's requests for one of the library's JavaScript modules until `release()`, so the handles that import it
 * attach late on both render modes (popover.spec.ts's `attach order` stall, shared). WebAssembly requests the
 * fingerprinted URL (`name.<hash>.js`); the route matches both. Call it before the page's first navigation.
 * @param page The page.
 * @param module The module's file name without `.js`, such as `focus-manager`.
 * @returns The stall.
 */
export async function stallModule(page: Page, module: string): Promise<ModuleStall> {
  const held: Route[] = [];
  let hits = 0;
  let released = false;
  await page.route(new RegExp(`/_content/Iodine\\.Headless\\.Blazor/js/${module}(\\.[0-9a-z]+)?\\.js$`), (route) => {
    hits += 1;
    if (released) {
      return route.continue();
    }
    held.push(route);
    return undefined;
  });
  return {
    hits: () => hits,
    release: async () => {
      released = true;
      for (const route of held.splice(0)) {
        await route.continue();
      }
    },
  };
}
