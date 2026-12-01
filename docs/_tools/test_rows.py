#!/usr/bin/env python3
"""Resolve every quoted title in the `Test:` rows of requirement documents to a port test.

Usage (from the repo root):
  python3 docs/_tools/test_rows.py                       # the gated documents (GATED below); exit 1 on an unresolved title
  python3 docs/_tools/test_rows.py docs/components/x.md  # any documents; exit 1 on an unresolved title
  python3 docs/_tools/test_rows.py --report all          # every document, counts only, exit 0 (read-only survey)

A `Test:` row names the Base UI titles (and the port's own) that prove a requirement. AGENTS.md: "A component is
`implemented` only when every `Test:` row is green at its layer", which needs a port test for each quoted title. This tool
compares the documents with the port's tests, where test_titles.py compares them with Base UI's.

A quoted title in a `Test:` row (from `Test:` to the end of its line, before a `Docs:` clause; a quoted single word, such
as an attribute value, is not a title) is resolved when:
  1. a port test carries it: an xUnit `DisplayName` under tests/, a Playwright `test(` or `test.describe(` under
     tests/browser/, or a vitest `it(` / `describe(` beside the TypeScript modules; whitespace is collapsed, a `port: ` prefix
     on the port's title is accepted, `$name` / `%s` placeholders match any text, and a port title that is the quoted title
     followed by ` (` or `: ` (one family's half of a Base UI title, "title (Slider)") counts;
  2. it names a Base UI suite the port runs as a shared suite (SUITES: "Base UI component API" is describeConformance, the
     port's PartConformanceTests); or
  3. the document carries a dated note for it: a line that quotes the title, holds a date (YYYY-MM-DD) and says how it runs
     or why it does not (one of NOTE_WORDS: "runs as", "renamed", "withdrawn", "does not arise", "not ported", ...).
Added 2026-12-01 (the field and form audit's F9)."""
import glob, os, re, sys

sys.path.insert(0, os.path.dirname(__file__))
from test_titles import titles as ts_titles  # noqa: E402

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), '..', '..'))
GATED = ['docs/components/field.md', 'docs/components/form.md', 'docs/components/fieldset.md', 'docs/components/input.md']
NOTE_WORDS = ('runs as', 'run as', 'runs under', 'renamed', 'withdrawn', 'does not arise', 'not ported', 'replaced by', 'react-only')
DATE = re.compile(r'\b20\d\d-\d\d-\d\d\b')
QUOTED = re.compile(r'"([^"]+)"')
DISPLAY = re.compile(r'DisplayName\s*=\s*"((?:[^"\\]|\\.)*)"')
DOCS = re.compile(r'`?Docs:')
# Base UI suites the port runs as shared suites: the quoted describe name, and a file whose presence proves the port's suite.
SUITES = {'Base UI component API': 'tests/Iodine.Headless.Tests.Components/Rendering/Conformance/PartConformanceTests.cs'}
REQ = re.compile(r'^- \*\*([A-Z]{3}-[A-Z0-9]{2,4}-\d{2,3})\*\*')


def norm(text):
    return re.sub(r'\s+', ' ', text).strip()


def port_titles():
    found = set()
    for path in glob.glob(os.path.join(ROOT, 'tests', '**', '*.cs'), recursive=True) + glob.glob(os.path.join(ROOT, 'tests', '**', '*.razor'), recursive=True):
        if f'{os.sep}bin{os.sep}' in path or f'{os.sep}obj{os.sep}' in path:
            continue
        for raw in DISPLAY.findall(open(path, encoding='utf-8').read()):
            found.add(norm(raw.replace('\\"', '"').replace('\\\\', '\\')))
    scripts = glob.glob(os.path.join(ROOT, 'tests', 'browser', '**', '*.ts'), recursive=True)
    scripts += glob.glob(os.path.join(ROOT, 'src', 'Iodine.Headless', 'js', '**', '*.test.ts'), recursive=True)
    for path in scripts:
        for _, title in ts_titles(path):
            found.add(norm(title))
    return found


def matcher(title):
    """A regex for a quoted title: placeholders match any text."""
    parts = re.split(r'(\$\{?\w+\}?|%[sdifjo])', title)
    return re.compile('^(?:port: )?' + ''.join('.+' if i % 2 else re.escape(p) for i, p in enumerate(parts)) + '$')


def rows(path):
    """(line number, requirement id, title) for every quoted title in a Test: row of the document."""
    out, current = [], None
    for number, line in enumerate(open(path, encoding='utf-8'), 1):
        m = REQ.match(line)
        if m:
            current = m.group(1)
        if 'Test:' not in line or current is None:
            continue
        segment = DOCS.split(line.split('Test:', 1)[1], 1)[0]
        for title in QUOTED.findall(segment):
            if ' ' in title.strip():
                out.append((number, current, norm(title)))
    return out


def noted(lines, number, title):
    for index, line in enumerate(lines, 1):
        if index == number or f'"{title}"' not in norm(line):
            continue
        lower = line.lower()
        if DATE.search(line) and any(word in lower for word in NOTE_WORDS):
            return True
    return False


def check(path, ported):
    lines = open(path, encoding='utf-8').read().split('\n')
    unresolved, total = [], 0
    for number, requirement, title in rows(path):
        total += 1
        if title in ported or f'port: {title}' in ported:
            continue
        if any(t.startswith((f'{title} (', f'{title}: ')) for t in ported):
            continue
        if title in SUITES and os.path.exists(os.path.join(ROOT, SUITES[title])):
            continue
        if ('$' in title or '%' in title) and any(matcher(title).match(t) for t in ported):
            continue
        if noted(lines, number, title):
            continue
        unresolved.append((number, requirement, title))
    return total, unresolved


def main(argv):
    survey = len(argv) >= 2 and argv[0] == '--report' and argv[1] == 'all'
    if survey:
        paths = sorted(glob.glob(os.path.join(ROOT, 'docs', 'components', '*.md')) + glob.glob(os.path.join(ROOT, 'docs', 'architecture', '*.md')))
    else:
        paths = [os.path.join(ROOT, p) for p in (argv or GATED)]
    ported = port_titles()
    failed = 0
    for path in paths:
        total, unresolved = check(path, ported)
        rel = os.path.relpath(path, ROOT)
        print(f'{rel}: {total} quoted titles, {len(unresolved)} unresolved')
        failed += len(unresolved)
        if not survey:
            for number, requirement, title in unresolved:
                print(f'  {rel}:{number} {requirement} "{title}"')
    if survey:
        print(f'total unresolved: {failed}')
        return 0
    return 1 if failed else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
