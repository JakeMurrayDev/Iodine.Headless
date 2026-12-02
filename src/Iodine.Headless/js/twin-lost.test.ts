// L3 (ADR 06 §1): a module whose channel learns that its twin is gone disposes the handle it returned to C#, so a lost
// circuit stops the handle's listeners, observers and timers (ADR 04 Amendments 2026-12-01, "Reports after loss": "each
// module's owner wires its handle's disposal"; the sweep of 2026-12-02). The channel's own loss detection is twin.test.ts's;
// here each module's attach is run with a channel whose `onLost` registrations the test can fire. Port titles: Base UI has
// no counterpart.
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createFakeTwin } from './test-support/fake-twin';
import type { TwinChannel, TwinHandle } from './twin';

const lost = vi.hoisted(() => ({ callbacks: [] as (() => void)[] }));

vi.mock('./twin', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./twin')>();
  return {
    ...actual,
    createTwinChannel(twin: Parameters<typeof actual.createTwinChannel>[0]): TwinChannel {
      const channel = actual.createTwinChannel(twin);
      const register = channel.onLost.bind(channel);
      return Object.assign(channel, {
        onLost(callback: () => void) {
          lost.callbacks.push(callback);
          register(callback);
        },
      });
    },
  };
});

const cleanups: (() => void)[] = [];

afterEach(() => {
  for (const cleanup of cleanups.splice(0)) {
    cleanup();
  }
  lost.callbacks.length = 0;
  document.body.replaceChildren();
});

function element<K extends keyof HTMLElementTagNameMap>(tag: K, id?: string): HTMLElementTagNameMap[K] {
  const created = document.createElement(tag);
  if (id) {
    created.id = id;
  }
  (created as HTMLElement & { getAnimations?: () => Animation[] }).getAnimations = () => [];
  document.body.append(created);
  return created;
}

interface Case {
  name: string;
  attach: () => Promise<TwinHandle>;
}

const twin = () => createFakeTwin().twin;

const cases: Case[] = [
  {
    name: 'button',
    attach: async () => (await import('./button')).attach(element('button'), JSON.stringify({ disabled: false, native: true, composite: false }), twin()),
  },
  {
    name: 'collapsible',
    attach: async () =>
      (await import('./collapsible')).attach(
        element('div', 'panel'),
        JSON.stringify({ open: false, mounted: false, status: null, keepMounted: false, hiddenUntilFound: false, suppressOpenAnimation: false, panelId: 'panel', openSelector: '[data-open]', style: null }),
        twin(),
      ),
  },
  {
    name: 'combobox (list)',
    attach: async () => (await import('./combobox')).attach(element('div'), JSON.stringify({ part: 'list', valueRevision: 0 }), twin()),
  },
  {
    name: 'dom',
    attach: async () => (await import('./dom')).attach(element('div'), JSON.stringify({}), twin()),
  },
  {
    name: 'form (control)',
    attach: async () => (await import('./form')).attach(element('input'), JSON.stringify({ control: { reportEvents: true } }), twin()),
  },
  {
    name: 'menu-filter (input)',
    attach: async () => (await import('./menu-filter')).attach(element('input'), JSON.stringify({ part: 'input', menuKey: 'menu-1', open: true }), twin()),
  },
  {
    name: 'positioning',
    attach: async () => {
      element('button', 'trigger');
      return (await import('./positioning')).attach(element('div'), JSON.stringify({ triggerId: 'trigger' }), twin());
    },
  },
  {
    name: 'tabs (list)',
    attach: async () =>
      (await import('./tabs')).attach(element('div'), JSON.stringify({ part: 'list', orientation: 'horizontal', activateOnFocus: false, controlled: false, reportClicks: false, reportFocus: false }), twin()),
  },
  {
    name: 'tabs (indicator)',
    attach: async () =>
      (await import('./tabs')).attach(element('span'), JSON.stringify({ part: 'indicator', orientation: 'horizontal', activateOnFocus: false, controlled: false, reportClicks: false, reportFocus: false }), twin()),
  },
  {
    name: 'toast (root)',
    attach: async () => (await import('./toast')).attach(element('div'), JSON.stringify({ revision: 0, part: 'root', directions: ['down'], lifecycle: 0 }), twin()),
  },
  {
    name: 'transitions',
    attach: async () =>
      (await import('./transitions')).attach(
        element('div'),
        JSON.stringify({
          open: false,
          mounted: false,
          status: null,
          enableIdleState: false,
          deferEndingState: false,
          keepMounted: false,
          hiddenUntilFound: false,
          hiddenWhenUnmounted: false,
          suppressEndingStyle: false,
          reportOpenComplete: false,
          revealOnBeforeMatch: false,
          unmountRequests: 0,
        }),
        twin(),
      ),
  },
];

describe('a lost twin', () => {
  it.each(cases)('port: $name disposes the handle it returned when its channel learns the twin is gone', async ({ attach }) => {
    const handle = await attach();
    const dispose = vi.spyOn(handle, 'dispose');
    cleanups.push(() => handle.dispose());

    expect(lost.callbacks.length).toBeGreaterThan(0);
    for (const callback of lost.callbacks) {
      callback();
    }

    expect(dispose).toHaveBeenCalled();
  });
});
