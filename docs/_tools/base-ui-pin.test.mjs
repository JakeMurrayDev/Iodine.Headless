// @vitest-environment node
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { readPin } from './base-ui-pin.mjs';

// ADR 11 Amendments 2026-12-01 (DP 2 (A), chosen by the user 2026-12-01): docs-lint's citation step reads the Base UI pin
// from docs/conventions.md section 1, so a re-pin (ADR 15 section 2 step 1) moves it in one place.
describe('the Base UI pin', () => {
  const table = (commitRow) => ['# Documentation conventions', '', '## 1. Scope and source pin', '', '| | |', '|---|---|', '| Version | **1.9.0** |', commitRow, '', '## 2. Next', ''].join('\n');

  it('is the tag and commit of section 1\'s Commit row', () => {
    expect(readPin(table('| Commit | `ad7ecda` (tag `v1.9.0`) |'))).toEqual({ tag: 'v1.9.0', commit: 'ad7ecda' });
  });

  it('reads the repository\'s own conventions', () => {
    expect(readPin(readFileSync('docs/conventions.md', 'utf8')).tag).toMatch(/^v\d+\.\d+\.\d+/);
  });

  it('is an error when section 1 has no Commit row with a tag, rather than a guess', () => {
    expect(() => readPin(table('| Commit | `ad7ecda` |'))).toThrow(/Commit row/);
    expect(() => readPin(['## 1. Scope', '', '## 2. Next', '| Commit | `ad7ecda` (tag `v1.9.0`) |'].join('\n'))).toThrow(/Commit row/);
  });
});
