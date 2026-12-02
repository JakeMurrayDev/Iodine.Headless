// @vitest-environment node
/// <reference types="node" />
// L3 lint (ADR 06 §1; the sweep of 2026-12-02): every module that creates a twin channel hands each handle it returns to C#
// to `disposeOnLost`, so a module added later cannot leave a lost circuit's listeners running. The one exception is
// `interactions`, whose handle channels send through `request` and `invoke`, which never mark a channel lost (the sessions'
// page-global state across circuits is ADR 04 Amendments 2026-12-01's evaluated, not implemented, item).
import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const directory = dirname(fileURLToPath(import.meta.url));
const exempt = new Set(['twin.ts', 'interactions.ts']);

function count(source: string, call: string): number {
  const code = source.replace(/\/\*[\s\S]*?\*\//g, '').replace(/\/\/.*$/gm, '');
  return code.split(call).length - 1;
}

const modules = readdirSync(directory)
  .filter((file) => file.endsWith('.ts') && !file.endsWith('.test.ts') && !file.endsWith('.d.ts') && !exempt.has(file))
  .map((file) => ({ file, source: readFileSync(join(directory, file), 'utf8') }))
  .filter(({ source }) => count(source, 'createTwinChannel(') > 0);

describe('twin channels', () => {
  it('port: the lint finds the modules that create a twin channel', () => {
    expect(modules.length).toBeGreaterThan(15);
  });

  it.each(modules.map(({ file, source }) => ({ file, created: count(source, 'createTwinChannel('), disposed: count(source, 'disposeOnLost(') })))(
    'port: $file hands every handle of a channel it creates to disposeOnLost',
    ({ created, disposed }) => {
      expect(disposed).toBeGreaterThanOrEqual(created);
    },
  );
});
