// @vitest-environment node
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { checkCitations, readPin } from './base-ui-pin.mjs';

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

// ADR 11 Amendments 2026-12-05 (DP 2 (A) of 2026-12-01, chosen by the user): docs-lint clones Base UI at the pin with no
// file contents, since reference/base-ui is not in the repository, and runs migrate-citations.mjs with --from and --to both
// at the pin. A citation naming a path the pinned tree lacks fails the step (exit 1); a clone or tool failure says the
// check did not run (exit 2), so it is not read as a citation finding.
describe('the citation check at the pin', () => {
  let root;
  let origin;
  let clones = 0;
  const git = (cwd, ...args) =>
    execFileSync('git', ['-c', 'user.name=Test', '-c', 'user.email=test@example.invalid', '-c', 'init.defaultBranch=main', ...args], {
      cwd,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'pipe'],
    });
  const write = (path, lines) => {
    mkdirSync(join(path, '..'), { recursive: true });
    writeFileSync(path, `${lines.join('\n')}\n`);
  };
  const doc = (name, source) => {
    const path = join(root, 'docs', name);
    write(path, ['- **MNU-01** — MUST. Opens.', `  Source: ${source}. Test: none.`]);
    return path;
  };
  const check = (options) => {
    const dir = join(root, `clone-${++clones}`);
    return { dir, ...checkCitations({ url: pathToFileURL(origin).href, dir, ...options }) };
  };

  beforeAll(() => {
    root = mkdtempSync(join(tmpdir(), 'base-ui-pin-'));
    origin = join(root, 'origin');
    mkdirSync(origin);
    git(origin, 'init', '-q');
    // A server that serves partial clones, as GitHub does.
    git(origin, 'config', 'uploadpack.allowFilter', 'true');
    write(join(origin, 'packages/react/src/menu/MenuRoot.tsx'), Array.from({ length: 40 }, (_, index) => `menu root ${index + 1}`));
    write(join(origin, 'packages/react/src/utils/useThing.ts'), ['use thing']);
    git(origin, 'add', '-A');
    git(origin, 'commit', '-q', '-m', 'v1');
    git(origin, 'tag', 'v1');
    // A file added after the pin, which a citation at the pin cannot name.
    write(join(origin, 'packages/react/src/later.ts'), ['later']);
    git(origin, 'add', '-A');
    git(origin, 'commit', '-q', '-m', 'after v1');
  });

  afterAll(() => rmSync(root, { recursive: true, force: true }));

  it('passes when every citation names a path in the pinned tree, from a clone of the tag with no file contents', () => {
    const result = check({ tag: 'v1', files: [doc('clean.md', '`menu/MenuRoot.tsx:5-8`, `utils/useThing.ts:1`')] });
    expect(result.status).toBe(0);
    expect(result.summary).toBe('2 citations: 2 unchanged, 0 moved, 0 flagged, 0 deleted, 0 unresolved, 0 skipped.');
    expect(git(result.dir, 'rev-parse', '--is-shallow-repository').trim()).toBe('true');
    expect(git(result.dir, 'config', 'remote.origin.partialclonefilter').trim()).toBe('blob:none');
    expect(existsSync(join(result.dir, 'packages'))).toBe(false);
  });

  it('fails, naming each line, when a citation names a path the pinned tree lacks', () => {
    const result = check({ tag: 'v1', files: [doc('wrong.md', '`menu/Missing.tsx:1-3`'), doc('later.md', '`later.ts:1`')] });
    expect(result.status).toBe(1);
    expect(result.summary).toBe('2 citations: 0 unchanged, 0 moved, 0 flagged, 0 deleted, 2 unresolved, 0 skipped.');
    expect(result.output).toContain('line 2: **unresolved** `menu/Missing.tsx:1-3`');
    expect(result.output).toContain('line 2: **unresolved** `later.ts:1`');
    expect(result.output).toContain('::error title=Unresolved citations::A Source citation names a path that is not in Base UI v1');
  });

  it('says the check did not run, not that a citation is wrong, when the pin cannot be cloned', () => {
    const result = check({ tag: 'v0.0.0-missing', files: [doc('clean-too.md', '`utils/useThing.ts:1`')] });
    expect(result.status).toBe(2);
    expect(result.output).toContain('::error title=Citation check did not run::Could not clone Base UI at v0.0.0-missing');
    expect(result.output).not.toContain('Unresolved citations');
  });

  it('says the check did not run when migrate-citations.mjs fails', () => {
    const result = check({ tag: 'v1', files: [join(root, 'docs', 'no-such-file.md')] });
    expect(result.status).toBe(2);
    expect(result.output).toContain('::error title=Citation check did not run::migrate-citations.mjs failed with exit 2');
    expect(result.output).not.toContain('Unresolved citations');
  });
});
