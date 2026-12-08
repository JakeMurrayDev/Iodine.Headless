// ADR 11 section 3, the red check: a test added by a pull request must fail against the base branch's src/.
//
//   node .github/scripts/red-check.mjs --base-sha <sha> --base-dir <checkout of that sha> [--layers l1,l2,generators,l3,l4]
//
// Run at the root of the pull request's head checkout, after `npm ci`. For each layer it lists the tests in the base
// checkout and in the head checkout, takes the names the head added, swaps the head checkout's src/ for the base's
// (the tests/ and fixtures stay the pull request's), runs the added tests at their layer, and fails when one passes.
// A layer whose test sources did not change is not even listed; a pull request that adds no test passes at once.
//
// A coverage title (ADR 11 Amendments 2026-11-19), one that ports behaviour the base already has, carries `@coverage`
// (Playwright), `[Trait("Coverage", "issue-N")]` (C#) or the vitest tag `coverage`. It runs against the base with the others but must pass there,
// and it is listed apart; its red is the planted fault the pull request quotes. An unmarked title is judged as before.
//
// An added L4 title is judged in each project it runs in (ADR 11 Amendments 2026-12-01, audit F7): each run is an entry
// of its own, `file::title [project]`, red unless the title carries `@coverage-<project>` (or `@coverage`), which makes
// that project's run a coverage run that must pass. A project the title skips is left out. The summary names each title
// whose render modes disagree, with the mode where it fails and the one where it passes (Amendments 2026-12-05).
//
// The first half of the file is pure and unit-tested (red-check.test.mjs); the second half drives the tools.
import { execFileSync, spawnSync } from 'node:child_process';
import { appendFileSync, existsSync, mkdirSync, readFileSync, rmSync } from 'node:fs';
import { join, relative } from 'node:path';
import { pathToFileURL } from 'node:url';

const decodeEntities = (text) =>
  text.replace(/&(quot|apos|lt|gt|amp|#(\d+)|#x([0-9a-fA-F]+));/g, (_, name, decimal, hex) => {
    if (decimal) return String.fromCodePoint(Number(decimal));
    if (hex) return String.fromCodePoint(parseInt(hex, 16));
    return { quot: '"', apos: "'", lt: '<', gt: '>', amp: '&' }[name];
  });

// ---- listings ----------------------------------------------------------------------------------------------------

/** @param {string} text the output of `dotnet test --list-tests json`, which may start with progress lines */
export function parseDotnetList(text) {
  const start = text.indexOf('{');
  const end = text.lastIndexOf('}');
  const report = JSON.parse(text.slice(start, end + 1));
  return report.testContainers.flatMap((container) => container.tests.map((test) => test.displayName));
}

/**
 * @param {string} text vitest's JSON reporter output @param {string} root the repository root
 * Names come from a run, not from `vitest list`, which shows an it.each title once with its placeholder.
 */
export function parseVitestList(text, root) {
  return [...vitestOutcomes(text, root).keys()];
}

function* playwrightSpecs(suite, titles) {
  for (const spec of suite.specs ?? []) yield { spec, titles: [...titles, spec.title] };
  for (const child of suite.suites ?? []) yield* playwrightSpecs(child, [...titles, child.title]);
}

/** @param {string} text the output of `playwright test --list --reporter=json`, which has one spec per project */
export function parsePlaywrightList(text) {
  const report = JSON.parse(text);
  const keys = new Set();
  for (const fileSuite of report.suites ?? []) {
    for (const { titles } of playwrightSpecs(fileSuite, [])) {
      keys.add(`tests/browser/${fileSuite.file}::${titles.join(' > ')}`);
    }
  }
  return [...keys];
}

/**
 * The Playwright specs marked as coverage ports, tagged `@coverage` (ADR 11 Amendments 2026-11-19), named as
 * `parsePlaywrightList` names them.
 * @param {string} text the output of `playwright test --list --reporter=json`
 */
export function parsePlaywrightCoverage(text) {
  const report = JSON.parse(text);
  const keys = new Set();
  for (const fileSuite of report.suites ?? []) {
    for (const { spec, titles } of playwrightSpecs(fileSuite, [])) {
      // The JSON listing gives a tag without its `@`.
      if ((spec.tags ?? []).some((tag) => tag.replace(/^@/, '') === COVERAGE_TAG.slice(1))) keys.add(`tests/browser/${fileSuite.file}::${titles.join(' > ')}`);
    }
  }
  return [...keys];
}

/** The Playwright tag of a coverage port. */
export const COVERAGE_TAG = '@coverage';

/**
 * The Playwright specs tagged as coverage in some projects only, `@coverage-<project>` (ADR 11 Amendments 2026-12-01):
 * a title whose change is on one render mode and whose flow the other mode already has, so that mode's run ports
 * coverage. Named as `parsePlaywrightList` names them, with the projects the tags name.
 * @param {string} text the output of `playwright test --list --reporter=json`
 * @returns {Map<string, Set<string>>}
 */
export function parsePlaywrightProjectCoverage(text) {
  const report = JSON.parse(text);
  const byName = new Map();
  const prefix = `${COVERAGE_TAG.slice(1)}-`;
  for (const fileSuite of report.suites ?? []) {
    for (const { spec, titles } of playwrightSpecs(fileSuite, [])) {
      for (const tag of spec.tags ?? []) {
        const bare = tag.replace(/^@/, '');
        if (!bare.startsWith(prefix) || bare.length === prefix.length) continue;
        const key = `tests/browser/${fileSuite.file}::${titles.join(' > ')}`;
        if (!byName.has(key)) byName.set(key, new Set());
        byName.get(key).add(bare.slice(prefix.length));
      }
    }
  }
  return byName;
}

/** The xUnit trait of a coverage port, `[Trait("Coverage", "issue-N")]`, as a filter that lists every marked test. */
export const COVERAGE_TRAIT_FILTER = 'Coverage=*';

/** The names `head` has more of than `base`: a multiset difference that keeps the head's order. */
export function addedNames(base, head) {
  const remaining = new Map();
  for (const name of base) remaining.set(name, (remaining.get(name) ?? 0) + 1);
  const added = [];
  for (const name of head) {
    const count = remaining.get(name) ?? 0;
    if (count > 0) remaining.set(name, count - 1);
    else added.push(name);
  }
  return added;
}

/**
 * Lint tests read the repository (documents, imports, source text) and are green on the base branch by
 * construction; their red run is the planted violation the pull request shows. They live in a `Lints` namespace (L1,
 * L2) or a `*.lint.test.ts` file (L3), which is what the check recognises.
 */
export function isExempt(layer, name) {
  if (layer === 'l3') return name.split('::')[0]?.endsWith('.lint.test.ts') ?? false;
  if (layer === 'l4') return false;
  return /\.Lints\./.test(name);
}

// ---- outcomes ----------------------------------------------------------------------------------------------------

/** @param {string} xml a JUnit report written by `--report-xunit-junit` @returns {Map<string, 'passed'|'failed'|'skipped'>} */
export function dotnetOutcomes(xml) {
  const outcomes = new Map();
  for (const match of xml.matchAll(/<testcase\b([^>]*?)(\/>|>([\s\S]*?)<\/testcase>)/g)) {
    const name = /\bname="([^"]*)"/.exec(match[1] ?? '')?.[1];
    if (name === undefined) continue;
    const body = match[3] ?? '';
    const status = /<(failure|error)\b/.test(body) ? 'failed' : /<skipped\b/.test(body) ? 'skipped' : 'passed';
    outcomes.set(decodeEntities(name), status);
  }
  return outcomes;
}

/** @param {string} text vitest's JSON reporter output @param {string} root the repository root */
export function vitestOutcomes(text, root) {
  const outcomes = new Map();
  for (const file of JSON.parse(text).testResults ?? []) {
    for (const test of file.assertionResults ?? []) {
      const key = `${relative(root, file.name)}::${[...test.ancestorTitles, test.title].join(' > ')}`;
      outcomes.set(key, test.status === 'passed' ? 'passed' : test.status === 'failed' ? 'failed' : 'skipped');
    }
  }
  return outcomes;
}

/**
 * The vitest tests marked as coverage ports (ADR 11 Amendments 2026-11-19), by vitest's own test tag
 * (`it(title, { tags: ['coverage'] }, ...)`, defined in vitest.config.ts), named as `vitestOutcomes` names them.
 * @param {string} text vitest's JSON reporter output @param {string} root the repository root
 */
export function vitestCoverage(text, root) {
  const keys = [];
  for (const file of JSON.parse(text).testResults ?? []) {
    for (const test of file.assertionResults ?? []) {
      if ((test.tags ?? []).includes(COVERAGE_TAG.slice(1))) keys.push(`${relative(root, file.name)}::${[...test.ancestorTitles, test.title].join(' > ')}`);
    }
  }
  return keys;
}

/**
 * Files vitest could not load (an import that does not resolve): a failed suite with no per-test results. Against the
 * base's src/ this is what a test file for a module the pull request adds looks like.
 * @param {string} text vitest's JSON reporter output @param {string} root the repository root
 */
export function vitestFailedFiles(text, root) {
  return (JSON.parse(text).testResults ?? [])
    .filter((file) => file.status === 'failed' && (file.assertionResults ?? []).length === 0)
    .map((file) => relative(root, file.name));
}

/**
 * Each Playwright title's result in each project it was listed in (ADR 11 Amendments 2026-12-01): `passed`, `skipped`,
 * `notrun` for a run that never started (no result: its worker died, the run was interrupted), or `failed` for any other
 * status (a time-out, an interruption). The JSON report has one spec per title with a test per project, or one spec per
 * project.
 * @param {string} text the Playwright JSON report
 * @returns {Map<string, Map<string, 'passed'|'failed'|'skipped'|'notrun'>>}
 */
export function playwrightProjectOutcomes(text) {
  const outcomes = new Map();
  for (const fileSuite of JSON.parse(text).suites ?? []) {
    for (const { spec, titles } of playwrightSpecs(fileSuite, [])) {
      const key = `tests/browser/${fileSuite.file}::${titles.join(' > ')}`;
      if (!outcomes.has(key)) outcomes.set(key, new Map());
      for (const test of spec.tests ?? []) {
        const status = test.results?.at(-1)?.status;
        outcomes
          .get(key)
          .set(test.projectName ?? '', status === undefined ? 'notrun' : status === 'passed' ? 'passed' : status === 'skipped' ? 'skipped' : 'failed');
      }
    }
  }
  return outcomes;
}

/**
 * The entries an added L4 title is judged by (ADR 11 Amendments 2026-12-01, audit F7): one per project it ran in,
 * `file::title [project]`. A run is a coverage run when the title is marked `@coverage`, or `@coverage-<project>` for
 * that project, and an ordinary one otherwise. A run that never started keeps its entry with no outcome, so it is
 * reported as not run and fails the check. A title skipped in every project stays one skipped entry; one absent from
 * the report stays one entry with no outcome, so it is reported as not run.
 * @param {{ added: string[], coverage: string[], projectCoverage: Map<string, Set<string>>,
 *   results: Map<string, Map<string, string>> }} input
 * @returns {{ added: string[], coverage: string[], outcomes: Map<string, string> }}
 */
export function splitByProject({ added, coverage, projectCoverage, results }) {
  const split = { added: [], coverage: [], outcomes: new Map() };
  const marked = new Set(coverage);
  for (const name of [...added, ...coverage]) {
    const byProject = results.get(name);
    const ran = [...(byProject ?? [])].filter(([, status]) => status !== 'skipped');
    if (byProject === undefined || ran.length === 0) {
      (marked.has(name) ? split.coverage : split.added).push(name);
      if (byProject !== undefined) split.outcomes.set(name, 'skipped');
      continue;
    }
    for (const [project, status] of ran) {
      const key = `${name} [${project}]`;
      const isCoverage = marked.has(name) || (projectCoverage.get(name)?.has(project) ?? false);
      (isCoverage ? split.coverage : split.added).push(key);
      if (status !== 'notrun') split.outcomes.set(key, status);
    }
  }
  return split;
}

/**
 * The L4 titles whose render modes disagree against the base (ADR 11 Amendments 2026-12-05; DP 1 (D) and E, chosen by
 * the user 2026-12-01): each fails in one project and passes in another, so the summary names it with both. A project
 * the title skips, or whose run never started, disagrees with nothing. `unmarked` lists the projects where it passes in
 * an ordinary run, which fails the check (Amendments 2026-12-01, audit F7); `redCoverage` the projects where it fails in
 * a coverage run (`@coverage`, or `@coverage-<project>` for that project), which fails the check too. A title with
 * neither is settled by its tags.
 * @param {{ added: string[], coverage: string[], projectCoverage: Map<string, Set<string>>,
 *   results: Map<string, Map<string, string>> }} input the input of `splitByProject`
 * @returns {{ name: string, failing: string[], passing: string[], unmarked: string[], redCoverage: string[] }[]}
 */
export function disagreeingModes({ added, coverage, projectCoverage, results }) {
  const found = [];
  const marked = new Set(coverage);
  for (const name of [...added, ...coverage]) {
    const byProject = [...(results.get(name) ?? [])];
    const failing = byProject.filter(([, status]) => status === 'failed').map(([project]) => project);
    const passing = byProject.filter(([, status]) => status === 'passed').map(([project]) => project);
    if (failing.length === 0 || passing.length === 0) continue;
    const isCoverage = (project) => marked.has(name) || (projectCoverage.get(name)?.has(project) ?? false);
    found.push({ name, failing, passing, unmarked: passing.filter((project) => !isCoverage(project)), redCoverage: failing.filter(isCoverage) });
  }
  return found;
}

// ---- the base's working tree ----------------------------------------------------------------------------------------

/**
 * The paths the pull request's head puts back after the base's src/ replaces its own: the L3 tests sit beside the
 * modules under src/, and so do their harnesses under js/test-support/. With the harnesses there, a test file that
 * still fails to load against the base imports the subject the pull request adds (issue 178: PR 170's
 * composite-list.test.ts failed to load only for want of its harness, so eight titles that passed counted as red).
 * @returns {string[]} git pathspecs, relative to the repository root
 */
export function headPathspecsOnBase() {
  return [':(glob)src/Iodine.Headless.Blazor/js/**/*.test.ts', ':(glob)src/Iodine.Headless.Blazor/js/test-support/**'];
}

// ---- verdict -----------------------------------------------------------------------------------------------------

/**
 * @param {string[]} added the added test names of one layer
 * @param {Map<string, string>} outcomes what running them against the base branch's src/ produced
 * @param {{ buildFailed?: boolean, failedFiles?: string[] }} [options] a layer that does not build against the base has
 *   every added test red; so does every added test of a vitest file that does not load (`failedFiles`)
 */
export function judge(added, outcomes, { buildFailed = false, failedFiles = [] } = {}) {
  const verdict = { red: [], unloadable: [], passed: [], skipped: [], notRun: [], ok: true };
  for (const name of added) {
    const outcome = buildFailed ? 'failed' : outcomes.get(name);
    if (outcome === undefined && failedFiles.includes(name.split('::')[0] ?? '')) {
      verdict.red.push(name);
      verdict.unloadable.push(name);
    } else if (outcome === 'failed') verdict.red.push(name);
    else if (outcome === 'passed') verdict.passed.push(name);
    else if (outcome === 'skipped') verdict.skipped.push(name);
    else verdict.notRun.push(name);
  }
  verdict.ok = verdict.passed.length === 0 && verdict.notRun.length === 0;
  return verdict;
}

/**
 * Coverage ports (ADR 11 Amendments 2026-11-19): titles for behaviour the base branch already has. They run against the
 * base like any added test, but they must pass there: one that is red there proves a change the pull request makes, so
 * its marker would hide that change, and the check fails. Their red is shown in the pull request with a planted fault.
 * One that cannot run against the base, its project not building there or its vitest file not loading, is not judged
 * (ADR 11 Amendments 2026-12-01, PR 474): it is listed apart, and it is judged whenever its project builds.
 * @param {string[]} coverage the added coverage titles of one layer
 * @param {Map<string, string>} outcomes what running them against the base branch's src/ produced
 * @param {{ buildFailed?: boolean, failedFiles?: string[] }} [options]
 */
export function judgeCoverage(coverage, outcomes, { buildFailed = false, failedFiles = [] } = {}) {
  const verdict = { passed: [], red: [], skipped: [], notRun: [], unjudged: [], ok: true };
  for (const name of coverage) {
    const outcome = buildFailed ? undefined : outcomes.get(name);
    if (buildFailed || (outcome === undefined && failedFiles.includes(name.split('::')[0] ?? ''))) verdict.unjudged.push(name);
    else if (outcome === 'passed') verdict.passed.push(name);
    else if (outcome === 'failed') verdict.red.push(name);
    else if (outcome === 'skipped') verdict.skipped.push(name);
    else verdict.notRun.push(name);
  }
  verdict.ok = verdict.red.length === 0 && verdict.notRun.length === 0;
  return verdict;
}

const names = (list) => list.map((name) => `- \`${name}\``).join('\n');

/** A title whose render modes disagree, as the summary names it (ADR 11 Amendments 2026-12-05). */
const modes = ({ name, failing, passing }) => `- \`${name}\`: fails on ${failing.join(', ')}, passes on ${passing.join(', ')}`;
const tags = (projects) => projects.map((project) => `\`${COVERAGE_TAG}-${project}\``).join(', ');

/**
 * @param {{ layer: string, added: string[], exempt: string[], coverage?: string[], verdict?: ReturnType<typeof judge>,
 *   coverageVerdict?: ReturnType<typeof judgeCoverage>, disagreeing?: ReturnType<typeof disagreeingModes> }[]} layers
 */
export function summarize(layers) {
  const lines = ['### Red check', ''];
  if (layers.every((layer) => layer.added.length === 0 && (layer.coverage ?? []).length === 0)) {
    const exempt = layers.reduce((total, layer) => total + layer.exempt.length, 0);
    lines.push(`No test was added, so there is nothing to run against the base branch.${exempt > 0 ? ` (${exempt} lint test(s) are exempt.)` : ''}`);
    return { markdown: lines.join('\n') + '\n', ok: true };
  }
  let ok = true;
  if (layers.some((layer) => layer.added.length > 0)) lines.push('| layer | added | red | passes |', '|---|---|---|---|');
  for (const { layer, added, verdict } of layers) {
    if (added.length === 0 || !verdict) continue;
    lines.push(`| ${layer} | ${added.length} | ${verdict.red.length} | ${verdict.passed.length} |`);
    ok &&= verdict.ok;
  }
  for (const { layer, exempt, verdict, disagreeing = [] } of layers) {
    if (verdict && verdict.passed.length > 0) {
      lines.push('', `**${layer}: each of these passes against the base branch's src/, so it proves nothing about the change:**`, names(verdict.passed));
    }
    const unmarked = disagreeing.filter((title) => title.unmarked.length > 0);
    if (unmarked.length > 0) {
      lines.push(
        '',
        `**${layer}: these fail against the base branch's src/ on one render mode and pass on another, where the run is not marked as coverage, so that run proves nothing about the change (ADR 11 Amendments 2026-12-01, audit F7). A title whose behaviour exists on one mode only skips the other in its own \`test.skip\` condition, with the reason (Amendments 2026-11-19, issue 301); a title whose flow the other mode already has runs there too and is tagged \`${COVERAGE_TAG}-<project>\` for it:**`,
        unmarked.map((title) => `${modes(title)} (skip ${title.unmarked.join(', ')}, or tag ${tags(title.unmarked)})`).join('\n'),
      );
    }
    const settled = disagreeing.filter((title) => title.unmarked.length === 0 && title.redCoverage.length === 0);
    if (settled.length > 0) {
      lines.push(
        '',
        `${layer}: these fail against the base branch's src/ on one render mode and pass on another, where they are tagged as coverage, so each run is judged as its tag says:`,
        settled.map((title) => `${modes(title)}, tagged ${tags(title.passing)}`).join('\n'),
      );
    }
    const unloadable = verdict?.unloadable ?? [];
    if (unloadable.length > 0) {
      const perFile = new Map();
      for (const name of unloadable) perFile.set(name.split('::')[0], (perFile.get(name.split('::')[0]) ?? 0) + 1);
      lines.push(
        '',
        `**${layer}: red (does not load): with the pull request's test files and harnesses put back, the test file still does not load against the base's src/ (it imports the subject the pull request adds), so its tests fail there:**`,
        [...perFile].map(([file, count]) => `- \`${file}\` (${count} tests)`).join('\n'),
      );
    }
    if (verdict && verdict.notRun.length > 0) {
      lines.push('', `**${layer}: these tests did not run against the base branch's src/ (a filter or host problem), so they cannot be shown red:**`, names(verdict.notRun));
    }
    if (exempt.length > 0) lines.push('', `${layer}: ${exempt.length} lint test(s) exempt (they verify the repository, not the base branch's src/).`);
  }
  const covered = layers.filter((layer) => (layer.coverage ?? []).length > 0 && layer.coverageVerdict);
  if (covered.length > 0) {
    lines.push(
      '',
      `#### Coverage titles (\`${COVERAGE_TAG}\`, or the \`Coverage\` trait)`,
      '',
      `Ports of behaviour the base branch already has: each runs against the base and must pass there, on every render mode that runs it (\`${COVERAGE_TAG}-<project>\` marks one mode's run). The pull request quotes each one failing under a planted fault (ADR 11 Amendments 2026-11-19).`,
      '',
      '| layer | coverage | passes | red | skipped |',
      '|---|---|---|---|---|',
    );
    for (const { layer, coverage, coverageVerdict } of covered) {
      lines.push(`| ${layer} | ${coverage.length} | ${coverageVerdict.passed.length} | ${coverageVerdict.red.length} | ${coverageVerdict.skipped.length} |`);
    }
    for (const { layer, coverageVerdict, disagreeing = [] } of covered) {
      ok &&= coverageVerdict.ok;
      if (coverageVerdict.red.length > 0) {
        lines.push('', `**${layer}: these are marked as coverage but fail against the base branch's src/, so they prove a change: drop the marker and let them count as red:**`, names(coverageVerdict.red));
      }
      const redOnOne = disagreeing.filter((title) => title.redCoverage.length > 0);
      if (redOnOne.length > 0) {
        lines.push(
          '',
          `**${layer}: of these, each passes against the base on one render mode and fails on another. A coverage title must pass there on every render mode that runs it (ADR 11 Amendments 2026-12-01 and 2026-12-05), so the base lacks the behaviour on the mode where it fails: the pull request changes it there (tag only the modes where it passes, \`${COVERAGE_TAG}-<project>\`, and let the other run count as red), or the title is not coverage there:**`,
          redOnOne.map((title) => `${modes(title)} (tag ${tags(title.passing)} only)`).join('\n'),
        );
      }
      if (coverageVerdict.notRun.length > 0) {
        lines.push('', `**${layer}: these coverage titles did not run against the base branch's src/:**`, names(coverageVerdict.notRun));
      }
      if ((coverageVerdict.unjudged ?? []).length > 0) {
        lines.push(
          '',
          `${layer}: these coverage titles are not judged (the project does not build against the base), or their test file does not load there; they are judged whenever they can run:`,
          names(coverageVerdict.unjudged),
        );
      }
    }
  }
  lines.push('', ok ? 'Every added test fails against the base branch, and every coverage title passes there.' : 'Show each test failing with its fix reverted before it counts (ADR 06 section 1, ADR 11 section 3).');
  return { markdown: lines.join('\n') + '\n', ok };
}

// ---- driving the tools -------------------------------------------------------------------------------------------

const layers = {
  l1: { kind: 'dotnet', project: 'tests/Iodine.Headless.Blazor.Tests', changedUnder: ['tests/Iodine.Headless.Blazor.Tests/'] },
  l2: { kind: 'dotnet', project: 'tests/Iodine.Headless.Blazor.Tests.Components', changedUnder: ['tests/Iodine.Headless.Blazor.Tests.Components/'] },
  generators: { kind: 'dotnet', project: 'tests/Iodine.Headless.Blazor.Tests.Generators', changedUnder: ['tests/Iodine.Headless.Blazor.Tests.Generators/'] },
  l3: { kind: 'vitest', changedUnder: ['src/Iodine.Headless.Blazor/js/'], changedSuffix: '.test.ts' },
  l4: { kind: 'playwright', changedUnder: ['tests/browser/'] },
};

function run(command, args, { cwd = process.cwd(), allowFailure = false } = {}) {
  const result = spawnSync(command, args, { cwd, encoding: 'utf8', maxBuffer: 256 * 1024 * 1024, stdio: ['ignore', 'pipe', 'pipe'] });
  if (!allowFailure && result.status !== 0) {
    throw new Error(`${command} ${args.slice(0, 4).join(' ')} failed (${result.status}):\n${result.stdout.slice(-2000)}\n${result.stderr.slice(-2000)}`);
  }
  return result;
}

// One Playwright listing per checkout: the names, the coverage marks and the per-project marks all read it.
const playwrightListings = new Map();
function playwrightListing(cwd) {
  if (!playwrightListings.has(cwd)) playwrightListings.set(cwd, run('npx', ['playwright', 'test', '--list', '--reporter=json'], { cwd }).stdout);
  return playwrightListings.get(cwd);
}

function dotnetBuild(project, cwd) {
  const result = run('dotnet', ['build', project, '-c', 'Release', '-v', 'q', '-nologo'], { cwd, allowFailure: true });
  return result.status === 0;
}

function listLayer(layer, cwd) {
  const config = layers[layer];
  if (config.kind === 'dotnet') {
    if (!dotnetBuild(config.project, cwd)) throw new Error(`${config.project} does not build at ${cwd}`);
    return parseDotnetList(run('dotnet', ['test', '--project', config.project, '-c', 'Release', '--no-build', '--list-tests', 'json'], { cwd }).stdout);
  }
  if (config.kind === 'vitest') {
    const report = join(cwd, 'red-check-list.json');
    run('npx', ['vitest', 'run', 'src/Iodine.Headless.Blazor/js', '--reporter=json', `--outputFile=${report}`], { cwd, allowFailure: true });
    const names = existsSync(report) ? parseVitestList(readFileSync(report, 'utf8'), cwd) : [];
    rmSync(report, { force: true });
    return names;
  }
  return parsePlaywrightList(playwrightListing(cwd));
}

/** The head's coverage titles of a layer (ADR 11 Amendments 2026-11-19). */
function listCoverage(layer, cwd) {
  const config = layers[layer];
  if (config.kind === 'dotnet') {
    // listLayer has built the project at `cwd`.
    const result = run('dotnet', ['test', '--project', config.project, '-c', 'Release', '--no-build', '--list-tests', 'json', '--filter-trait', COVERAGE_TRAIT_FILTER], { cwd, allowFailure: true });
    return result.stdout.includes('{') ? parseDotnetList(result.stdout) : [];
  }
  if (config.kind === 'vitest') {
    const report = join(cwd, 'red-check-coverage.json');
    run('npx', ['vitest', 'run', 'src/Iodine.Headless.Blazor/js', '--reporter=json', `--outputFile=${report}`], { cwd, allowFailure: true });
    const keys = existsSync(report) ? vitestCoverage(readFileSync(report, 'utf8'), cwd) : [];
    rmSync(report, { force: true });
    return keys;
  }
  return parsePlaywrightCoverage(playwrightListing(cwd));
}

/** The head's per-project coverage tags of the L4 titles (ADR 11 Amendments 2026-12-01). */
function listProjectCoverage(cwd) {
  return parsePlaywrightProjectCoverage(playwrightListing(cwd));
}

function runLayer(layer, added, resultsDir) {
  const config = layers[layer];
  const cwd = process.cwd();
  mkdirSync(resultsDir, { recursive: true });
  if (config.kind === 'dotnet') {
    if (!dotnetBuild(config.project, cwd)) return { buildFailed: true, outcomes: new Map() };
    const outcomes = new Map();
    for (let i = 0; i < added.length; i += 200) {
      const file = `${layer}-${i}.xml`;
      const filters = added.slice(i, i + 200).flatMap((name) => ['--filter-display-name', name]);
      run('dotnet', ['test', '--project', config.project, '-c', 'Release', '--no-build', ...filters, '--report-xunit-junit', '--report-xunit-junit-filename', file, '--results-directory', resultsDir], { allowFailure: true });
      const report = join(resultsDir, file);
      if (existsSync(report)) for (const [name, status] of dotnetOutcomes(readFileSync(report, 'utf8'))) outcomes.set(name, status);
    }
    return { buildFailed: false, outcomes };
  }
  if (config.kind === 'vitest') {
    const report = join(resultsDir, `${layer}.json`);
    run('npx', ['vitest', 'run', 'src/Iodine.Headless.Blazor/js', '--reporter=json', `--outputFile=${report}`], { allowFailure: true });
    if (!existsSync(report)) return { buildFailed: false, outcomes: new Map(), failedFiles: [] };
    const text = readFileSync(report, 'utf8');
    return { buildFailed: false, outcomes: vitestOutcomes(text, cwd), failedFiles: vitestFailedFiles(text, cwd) };
  }
  // The fixture host is part of what the base branch's src/ must build for.
  if (!dotnetBuild('tests/Iodine.Headless.Blazor.Fixtures', cwd)) return { buildFailed: true, outcomes: new Map() };
  const files = [...new Set(added.map((key) => key.split('::')[0]))];
  const report = join(resultsDir, `${layer}.json`);
  spawnSync('npx', ['playwright', 'test', ...files, '--reporter=json'], {
    cwd,
    encoding: 'utf8',
    maxBuffer: 256 * 1024 * 1024,
    stdio: 'inherit',
    env: { ...process.env, PLAYWRIGHT_JSON_OUTPUT_NAME: report },
  });
  return { buildFailed: false, outcomes: new Map(), projectResults: existsSync(report) ? playwrightProjectOutcomes(readFileSync(report, 'utf8')) : new Map() };
}

function main() {
  const options = {};
  for (let i = 2; i < process.argv.length; i += 2) options[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];
  const baseSha = options['base-sha'];
  const baseDir = options['base-dir'];
  if (!baseSha || !baseDir) throw new Error('usage: red-check.mjs --base-sha <sha> --base-dir <dir> [--layers l1,l2,...]');
  const selected = (options['layers'] ?? Object.keys(layers).join(',')).split(',');
  const changed = execFileSync('git', ['diff', '--name-only', baseSha, 'HEAD'], { encoding: 'utf8' }).split('\n').filter(Boolean);

  const results = [];
  for (const layer of selected) {
    const config = layers[layer];
    const touched = changed.some((path) => config.changedUnder.some((prefix) => path.startsWith(prefix)) && (!config.changedSuffix || path.endsWith(config.changedSuffix)));
    if (!touched) {
      results.push({ layer, added: [], coverage: [], exempt: [] });
      continue;
    }
    const all = addedNames(listLayer(layer, baseDir), listLayer(layer, process.cwd()));
    const marked = new Set(listCoverage(layer, process.cwd()));
    results.push({
      layer,
      added: all.filter((name) => !isExempt(layer, name) && !marked.has(name)),
      coverage: all.filter((name) => !isExempt(layer, name) && marked.has(name)),
      exempt: all.filter((name) => isExempt(layer, name)),
      projectCoverage: layers[layer].kind === 'playwright' ? listProjectCoverage(process.cwd()) : new Map(),
    });
  }

  if (results.some((result) => result.added.length > 0 || result.coverage.length > 0)) {
    // The base branch's src/, the pull request's tests/ and fixtures. The L3 tests and their harnesses sit beside the
    // modules under src/, so the pull request's *.test.ts files and js/test-support/ are put back after the swap.
    rmSync('src', { recursive: true, force: true });
    execFileSync('git', ['checkout', baseSha, '--', 'src']);
    for (const pathspec of headPathspecsOnBase()) {
      spawnSync('git', ['checkout', 'HEAD', '--', pathspec], { stdio: 'ignore' });
    }
    for (const result of results) {
      const coverage = result.coverage ?? [];
      if (result.added.length === 0 && coverage.length === 0) continue;
      // Every added title runs against the base, marked or not; only the verdict differs.
      const run = runLayer(result.layer, [...result.added, ...coverage], join(process.cwd(), 'red-check-results'));
      const { buildFailed, failedFiles } = run;
      let outcomes = run.outcomes;
      if (run.projectResults && !buildFailed) {
        // L4: one entry per project the title ran in (ADR 11 Amendments 2026-12-01), and the titles whose render modes
        // disagree, for the summary (Amendments 2026-12-05).
        const input = { added: result.added, coverage, projectCoverage: result.projectCoverage, results: run.projectResults };
        result.disagreeing = disagreeingModes(input);
        const split = splitByProject(input);
        result.added = split.added;
        result.coverage = split.coverage;
        outcomes = split.outcomes;
      }
      if (result.added.length > 0) result.verdict = judge(result.added, outcomes, { buildFailed, failedFiles });
      if (result.coverage.length > 0) result.coverageVerdict = judgeCoverage(result.coverage, outcomes, { buildFailed, failedFiles });
    }
  }

  const { markdown, ok } = summarize(results);
  if (process.env['GITHUB_STEP_SUMMARY']) appendFileSync(process.env['GITHUB_STEP_SUMMARY'], markdown);
  process.stdout.write(markdown);
  process.exit(ok ? 0 : 1);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) main();
