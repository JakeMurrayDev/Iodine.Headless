// The Base UI pin, read from docs/conventions.md section 1 (ADR 11 Amendments 2026-12-01). docs-lint's citation step
// clones Base UI at this tag, so a re-pin (ADR 15 section 2 step 1) changes the tag in the conventions and nowhere else.
//
//   node docs/_tools/base-ui-pin.mjs [docs/conventions.md]   prints the tag, such as v1.9.0
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

/**
 * The tag and commit of section 1's `| Commit | \`<sha>\` (tag \`<tag>\`) |` row.
 * @param {string} markdown the text of docs/conventions.md
 * @returns {{ tag: string, commit: string }}
 */
export function readPin(markdown) {
  const section = /^## 1\.[^\n]*\n([\s\S]*?)(?=^## |(?![\s\S]))/m.exec(markdown)?.[1] ?? '';
  const row = /^\| Commit \| `([0-9a-f]{7,40})` \(tag `([^`]+)`\) \|/m.exec(section);
  if (!row) throw new Error('docs/conventions.md section 1 has no Commit row of the form | Commit | `<sha>` (tag `<tag>`) |');
  return { tag: row[2], commit: row[1] };
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  try {
    process.stdout.write(`${readPin(readFileSync(process.argv[2] ?? 'docs/conventions.md', 'utf8')).tag}\n`);
  } catch (error) {
    process.stderr.write(`${error.message}\n`);
    process.exitCode = 2;
  }
}
