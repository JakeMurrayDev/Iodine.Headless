// The Base UI pin, read from docs/conventions.md section 1, and docs-lint's citation check at that pin (ADR 11 Amendments
// 2026-12-05; DP 2 (A), chosen by the user 2026-12-01). The check clones Base UI at the tag, so a re-pin (ADR 15 section 2
// step 1) changes the tag in the conventions and nowhere else.
//
//   node docs/_tools/base-ui-pin.mjs [docs/conventions.md]                      prints the tag, such as v1.9.0
//   node docs/_tools/base-ui-pin.mjs --check-citations <dir> [--url <repo>]    clones Base UI at the tag into <dir>, which
//                                                                                must not exist, and checks every Source
//                                                                                citation under docs/ against it
//
// The check exits 0 when every citation resolves, 1 when one names a path the pinned tree lacks, and 2 when it did not
// run (no pin, no clone, or the tool failed). `--url` defaults to Base UI's repository; a local clone that holds the tag
// (reference/base-ui) works too.
import { spawnSync } from 'node:child_process';
import { appendFileSync, readFileSync } from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';

/** Base UI's repository, which docs-lint clones at the pin. */
export const BASE_UI_URL = 'https://github.com/mui/base-ui';

const migrateCitations = fileURLToPath(new URL('./migrate-citations.mjs', import.meta.url));

const didNotRun = (message) => `::error title=Citation check did not run::${message}\n`;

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

/**
 * Checks that every `Source:` citation names a path in Base UI at `tag` (docs/conventions.md section 3.1). Clones the tag
 * into `dir` with no file contents (`--depth 1 --filter=blob:none --no-checkout`: the tool needs the tag's trees only),
 * then runs migrate-citations.mjs with `--from` and `--to` both at the tag, so the diff is empty and any citation it
 * cannot resolve names a wrong path.
 * @param {{ tag: string, dir: string, url?: string, files?: string[] }} options `files` default to every Markdown file
 *   under docs/
 * @returns {{ status: 0 | 1 | 2, output: string, summary: string }} the exit status (0 every citation resolves, 1 one does
 *   not, 2 the check did not run), the tool's report with the GitHub annotation, and the report's counts line
 */
export function checkCitations({ tag, dir, url = BASE_UI_URL, files = [] }) {
  const clone = spawnSync('git', ['clone', '--quiet', '--depth', '1', '--filter=blob:none', '--no-checkout', '--branch', tag, url, dir], { encoding: 'utf8' });
  if (clone.status !== 0) {
    return { status: 2, output: `${clone.stderr}${didNotRun(`Could not clone Base UI at ${tag}. This is not a citation finding; re-run the job.`)}`, summary: '' };
  }
  const tool = spawnSync(process.execPath, [migrateCitations, '--from', tag, '--to', tag, '--repo', dir, ...files], { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
  // The report's third line counts the citations by kind.
  const summary = tool.stdout.split('\n')[2] ?? '';
  if (tool.status === 0) return { status: 0, output: tool.stdout, summary };
  if (tool.status === 1) {
    return {
      status: 1,
      output: `${tool.stdout}::error title=Unresolved citations::A Source citation names a path that is not in Base UI ${tag} (listed above). Correct the path per docs/conventions.md section 3.1.\n`,
      summary,
    };
  }
  return { status: 2, output: `${tool.stdout}${tool.stderr}${didNotRun(`migrate-citations.mjs failed with exit ${tool.status} (its error is above). This is not a citation finding.`)}`, summary };
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const argv = process.argv.slice(2);
  if (argv[0] === '--check-citations') {
    const dir = argv[1];
    const urlAt = argv.indexOf('--url');
    let tag;
    try {
      if (!dir) throw new Error('usage: base-ui-pin.mjs --check-citations <dir> [--url <repo>]');
      tag = readPin(readFileSync('docs/conventions.md', 'utf8')).tag;
    } catch (error) {
      process.stdout.write(`${error.message}\n${didNotRun('The Base UI pin could not be read (above). This is not a citation finding.')}`);
      process.exitCode = 2;
    }
    if (tag) {
      const { status, output, summary } = checkCitations({ tag, dir, url: urlAt >= 0 ? argv[urlAt + 1] : BASE_UI_URL });
      process.stdout.write(output);
      if (summary && process.env['GITHUB_STEP_SUMMARY']) appendFileSync(process.env['GITHUB_STEP_SUMMARY'], `${summary}\n`);
      process.exitCode = status;
    }
  } else {
    try {
      process.stdout.write(`${readPin(readFileSync(argv[0] ?? 'docs/conventions.md', 'utf8')).tag}\n`);
    } catch (error) {
      process.stderr.write(`${error.message}\n`);
      process.exitCode = 2;
    }
  }
}
