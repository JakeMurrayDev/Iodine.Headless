#!/usr/bin/env python3
"""Resolve every quoted title in the `Test:` rows of requirement documents to a port test.

Usage (from the repo root):
  python3 docs/_tools/test_rows.py                       # every document; exit 1 on an unresolved title the allowlist does
                                                         # not hold, or on an allowlist line that no longer matches one (CI)
  python3 docs/_tools/test_rows.py docs/components/x.md  # the named documents, every unresolved title listed; exit 1 on any
  python3 docs/_tools/test_rows.py --report all          # every document, counts only, exit 0 (read-only survey)
  python3 docs/_tools/test_rows.py --report gaps         # every unresolved title as an allowlist line, exit 0
  python3 docs/_tools/test_rows.py --write-describes     # re-record DESCRIBES from the pin (needs reference/base-ui)
  python3 docs/_tools/test_rows_tests.py                 # the tool's unit tests

A `Test:` row names the Base UI titles (and the port's own) that prove a requirement. AGENTS.md: "A component is
`implemented` only when every `Test:` row is green at its layer", which needs a port test for each quoted title. This tool
compares the documents with the port's tests, where test_titles.py compares them with Base UI's.

A quoted title in a `Test:` row is a double-quoted text from `Test:` to the end of its line, before a `Docs:` clause, that
holds a space (a quoted single word, such as an attribute value, is not a title). Outside a title a code span is skipped. A
quote escaped as \\" belongs to the title; so does a nested quote: inside a title, a quote that follows a space, `=`, `(` or
`[` and comes before a character that is not a space opens a nested quote, and any other quote closes the innermost one
("should pass "name" and "value" as part of the event.target", "sets aria-orientation="$orientation""). Two kinds of quote
are commentary, not citations: one right after `comment` or `comment:` (a comment in Base UI's test), and one inside the
parenthesis of a `none (...)` (a CHANGELOG or docs text on a row that cites no test). A title's layer is the last
`[L1]`..`[L4]` tag before it in the row. A title is resolved when:
  1. a port test carries it: an xUnit `DisplayName` under tests/ (a test without one by its method name, `_` read as a
     space); a Playwright `test(` or `test.describe(` under tests/browser/, or a vitest `it(` / `describe(` beside the
     TypeScript modules, or a call of a name a test file declares to take a title (a test extended with fixtures,
     `const touchTest = test.extend...`; a helper whose first parameter is `title: string`, such as `perDelay`), with
     the title a string, a choice of two (`cond ? 'a' : 'b'`, inline or as `const title` just before), or a row of a
     literal table the call loops over (`for (const [title, ...] of [[...], ...])`, `for (const { title } of cases)`). Whitespace
     is collapsed; a `port: ` prefix on either side is accepted; a port title that is the quoted title followed by ` (` or
     `: ` (one family's half of a Base UI title, "title (Slider)") counts, and so does an xUnit DisplayName that prefixes
     the title with its part (PART_PREFIX, "<Toast.Title /> title", Base UI's `describe.each('<$name />')`). Placeholders (`$name`, `${expr}`, `%s`) match
     any text, on either side; when both titles have them, a port placeholder takes one word, so two templates cannot each
     swallow the other's words; a template with fewer than MIN_LITERAL letters or two words of its own matches nothing.
     A quoted `…` (or `...`) abbreviates any text; one that opens the title stands for the start of the last title before it
     in the row that is not itself abbreviated ("…with Space" after "keeps focus on the trigger when opened with Enter").
     A quoted describe path, "describe › title" (describe blocks joined by ` › `), matches a port test inside describe
     blocks of those titles;
  2. it names a Base UI suite the port runs as a shared suite (SUITES: "Base UI component API" is describeConformance, the
     port's PartConformanceTests);
  3. the document carries a dated note for it: a line that quotes the title, holds a date (YYYY-MM-DD) and says how it runs
     or why it does not (one of NOTE_WORDS: "runs as", "renamed", "restated", "withdrawn", "does not arise", "not ported",
     "not a test title", ...); or
  4. it names a Base UI describe block (DESCRIBES, `test_rows.describes.json`, recorded from the pin by --write-describes,
     so CI needs no `reference/`) and every title inside that block resolves by rule 1 or 3. The block is the one in the
     Base UI test file the row names last before the title; with none, the blocks of that name in every file.
A requirement the port withdraws whole (`Port: withdrawn`, not `withdrawn in part`, on its bullet line, at the start of a
line of its bullet, or in its index row) needs no green test, so its Test: row is not checked.
A title that resolves none of these ways is a gap: a cited Base UI test the port does not have yet. The allowlist
(ALLOWLIST, `test_rows.allow`) holds the known gaps, one per line, `document<TAB>requirement<TAB>layer<TAB>title`, recorded in
docs/_qa-notes.md's "Untested citations triage"; porting a gap removes its line, and a line that no longer matches a gap fails
the check, so the list only shrinks. Added 2026-12-01 (the field and form audit's F9); the tokenizer, the commentary rules,
the templates, the abbreviations, the describe paths and blocks, the declared and looped test names, the withdrawn
requirements and the allowlist 2026-12-02 (the untested citations triage, ADR 11 Amendments 2026-12-02)."""
import glob, json, os, re, sys

sys.path.insert(0, os.path.dirname(__file__))
from test_titles import read_string, skip_balanced  # noqa: E402

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), '..', '..'))
TOOLS = os.path.dirname(os.path.abspath(__file__))
ALLOWLIST = os.path.join(TOOLS, 'test_rows.allow')
# The Base UI describe blocks the rows quote, with the titles inside each, read from the pin by --write-describes.
DESCRIBES = os.path.join(TOOLS, 'test_rows.describes.json')
BASE_UI = os.path.join(ROOT, 'reference', 'base-ui', 'packages')
NOTE_WORDS = ('runs as', 'run as', 'runs under', 'renamed', 'restated', 'withdrawn', 'does not arise', 'not ported', 'replaced by',
              'react-only', 'not a test title')
DATE = re.compile(r'\b20\d\d-\d\d-\d\d\b')
DISPLAY = re.compile(r'DisplayName\s*=\s*"((?:[^"\\]|\\.)*)"')
# A test attribute without a DisplayName, then the method it marks (attributes and modifiers in between).
BARE = re.compile(r'\[(?:Fact|Theory)\](?:\s*\[[^\]]*\])*\s*(?:public\s+)?(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(')
DOCS = re.compile(r'`?Docs:')
LAYER = re.compile(r'\[(L[1-4])\]')
# $name, ${expression} (one level of nested braces), %s and its kin: a parametrized title's slots.
PLACEHOLDER = re.compile(r'\$\{(?:[^{}]|\{[^{}]*\})*\}|\$\w+|%[sdifjop]')
ELLIPSIS = re.compile(r'…|\.\.\.')
PATH = ' › '
# Base UI suites the port runs as shared suites: the quoted describe name, and a file whose presence proves the port's suite.
SUITES = {'Base UI component API': 'tests/Iodine.Headless.Blazor.Tests.Components/Rendering/Conformance/PartConformanceTests.cs'}
# The Base UI test file a row names before a title: `MenuItem.test.tsx`, `popupConformanceTests.tsx`.
SOURCE = re.compile(r'`(?:[\w./-]*/)?([\w.-]+\.(?:test|spec)\.tsx?|\w+ConformanceTests\.tsx?)`')
# An xUnit DisplayName that flattens Base UI's `describe.each('<$name />')` into a prefix: "<Toast.Title /> renders the title"
# is also "renders the title" and the path "<Toast.Title /> › renders the title".
PART_PREFIX = re.compile(r'^(<[\w.]+ ?/>) (?!›)(.+)$')
REQ = re.compile(r'^- \*\*([A-Z]{3}-[A-Z0-9]{2,4}-\d{2,3})\*\*')
# it/test/describe calls of vitest and Playwright. The curried modifiers take their own arguments first, `it.each(rows)(title)`.
MODIFIERS = r'((?:\.(?:each|for|skipIf|runIf|skip|only|todo|concurrent|sequential|serial|parallel|fixme|fail))*)\s*\('
CALL = re.compile(r'\b(it|test|describe)' + MODIFIERS)
# Other names a test file declares that take a title: a Playwright test extended with fixtures (`const touchTest =
# test.extend<...>(...)`), and a helper whose first parameter is the title (`function perDelay(title: string, ...)`,
# `const morph = (title: string, ...) =>`). Each call of one is a test.
ALIAS = re.compile(r'\b(?:const|let)\s+(\w+)\s*=\s*\w+\.extend\b|\bfunction\s+(\w+)\s*\(\s*title\s*:\s*string|\b(?:const|let)\s+(\w+)\s*=\s*\(\s*title\s*:\s*string')
CURRIED = ('.each', '.for', '.skipIf', '.runIf')
# A template must keep this much literal text, so "%s" or "$name" alone resolves nothing.
MIN_LITERAL = 8


def norm(text):
    return re.sub(r'\s+', ' ', text).strip()


def quoted(segment):
    """(offset, end, title) for each double-quoted text of a Test: row segment, by the rule in the module's docstring;
    [offset, end) spans the quotes."""
    out, i, n, depth, start = [], 0, len(segment), 0, 0
    while i < n:
        c = segment[i]
        if c == '\\' and segment.startswith('\\"', i):
            i += 2
            continue
        if depth == 0:
            if c == '`':
                end = segment.find('`', i + 1)
                i = n if end < 0 else end + 1
                continue
            if c == '"':
                depth, start = 1, i + 1
            i += 1
            continue
        if c == '"':
            before, after = segment[i - 1], segment[i + 1:i + 2]
            if (before.isspace() or before in '=([') and after and not after.isspace() and after not in ',;.)':
                depth += 1
            else:
                depth -= 1
                if depth == 0:
                    out.append((start - 1, i + 1, segment[start:i].replace('\\"', '"')))
        i += 1
    return out


def aliases(paths):
    """The names ALIAS finds in these TypeScript files, minus it/test/describe."""
    found = set()
    for path in paths:
        for groups in ALIAS.findall(open(path, encoding='utf-8').read()):
            found.update(g for g in groups if g)
    return found - {'it', 'test', 'describe'}


def calls(path, names=()):
    """(kind, title, start, end) for every it/test/describe call of a TypeScript test file, and every call of `names`
    (kind 'test'); [start, end) spans the call."""
    s = open(path, encoding='utf-8').read()
    pattern = CALL if not names else re.compile(r'\b(it|test|describe|' + '|'.join(sorted(names)) + ')' + MODIFIERS)
    out = []
    for m in pattern.finditer(s):
        kind, mods = m.group(1), m.group(2)
        kind = kind if kind in ('it', 'test', 'describe') else 'test'
        opening = m.end() - 1
        if any(mods.find(c) >= 0 for c in CURRIED):
            j = skip_balanced(s, opening)
            while j < len(s) and s[j] in ' \t\r\n':
                j += 1
            if j >= len(s) or s[j] != '(':
                continue
            opening = j
        title, _ = read_string(s, opening + 1)
        found = [title] if title is not None else chosen(s, opening + 1)
        for title in found:
            if title.strip():
                out.append((kind, norm(title), m.start(), skip_balanced(s, opening)))
    return out + looped(s, names)


# A title chosen between two literals: `test(touch ? 'a' : 'b', ...)`, or `const title = sequential ? 'a' : 'b';` before
# `test(title, ...)`.
TERNARY = re.compile(r'\s*[\w.!]+\s*\?\s*(?=[\'"`])')
DECLARED_TITLE = re.compile(r'\b(?:const|let)\s+title\s*=\s*')


def chosen(s, i):
    """The two literal titles of a test call whose first argument, at s[i], is `cond ? 'a' : 'b'`, or `title` declared
    just before as one; [] otherwise."""
    if re.match(r'\s*title\s*[,)]', s[i:i + 20]):
        declared = list(DECLARED_TITLE.finditer(s, max(0, i - 600), i))
        if not declared:
            return []
        i = declared[-1].end()
    m = TERNARY.match(s, i)
    if not m:
        return []
    first, j = read_string(s, m.end())
    colon = re.match(r'\s*:\s*', s[j:j + 20])
    if first is None or not colon:
        return []
    second, _ = read_string(s, j + colon.end())
    return [first, second] if second is not None else []


def closing(s, i):
    """s[i] is `[` or `{`: the index just after its match, skipping strings and comments."""
    pairs, depth, n = {'[': ']', '{': '}', '(': ')'}, [], len(s)
    while i < n:
        c = s[i]
        if c in '\'"`':
            j = i + 1
            while j < n and s[j] != c:
                j += 2 if s[j] == '\\' else 1
            i = j + 1
            continue
        if s.startswith('//', i):
            i = s.find('\n', i)
            i = n if i < 0 else i
            continue
        if c in pairs:
            depth.append(pairs[c])
        elif depth and c == depth[-1]:
            depth.pop()
            if not depth:
                return i + 1
        i += 1
    return n


def elements(s, i):
    """The top-level elements of the array literal at s[i] == '[', as source text."""
    end, out, start, k = closing(s, i) - 1, [], i + 1, i + 1
    while k < end:
        c = s[k]
        if c in '[{(':
            k = closing(s, k)
            continue
        if c in '\'"`':
            k = read_string(s, k)[1]
            continue
        if s.startswith('//', k):
            k = s.find('\n', k) if s.find('\n', k) >= 0 else end
            continue
        if c == ',':
            out.append(s[start:k])
            start = k + 1
        k += 1
    if s[start:end].strip():
        out.append(s[start:end])
    out = [re.sub(r'^(?:\s*//[^\n]*\n)+', '', e).strip() for e in out]
    return [e for e in out if e]


LOOP = re.compile(r'\bfor\s*\(\s*const\s*(\[[^\]]*\]|\{[^}]*\})\s*of\s*(\[|\w+)')
TITLE_PROPERTY = re.compile(r'\btitle\s*:\s*([\'"`])')


def looped(s, names=()):
    """Titles of tests declared in a loop over a literal table, `for (const [title, ...] of [['a title', ...], ...])
    test(title, ...)` or `for (const { title, ... } of cases) test(title, ...)` with `cases` an array literal of objects
    holding `title: '...'`: (kind, title, start, end) at the loop's test call."""
    callers = '|'.join(['it', 'test'] + sorted(names))
    out = []
    for m in LOOP.finditer(s):
        binder, source = m.group(1), m.group(2)
        fields = [f.strip().split(':')[0].strip() for f in binder[1:-1].split(',')]
        if 'title' not in fields:
            continue
        if source == '[':
            table = m.end() - 1
            body = s.find('{', closing(s, table))
        else:
            declared = re.search(r'\b(?:const|let)\s+' + re.escape(source) + r'\b[^=]*=\s*\[', s)
            if not declared:
                continue
            table, body = declared.end() - 1, s.find('{', m.end())
        if body < 0:
            continue
        call = re.compile(r'\b(?:' + callers + r')(?:\.\w+)*\(\s*title\b').search(s, body, closing(s, body))
        if not call:
            continue
        for element in elements(s, table):
            title = None
            if binder.startswith('[') and element.startswith('['):
                parts = elements(element, 0)
                index = fields.index('title')
                if index < len(parts):
                    title, _ = read_string(parts[index], 0)
            elif binder.startswith('{') and element.startswith('{'):
                prop = TITLE_PROPERTY.search(element)
                if prop:
                    title, _ = read_string(element, prop.end() - 1)
            if title and title.strip():
                out.append(('test', norm(title), call.start(), call.end()))
    return out


def ts_tests(path, names=()):
    """Every vitest or Playwright title of a TypeScript file, with each describe path that ends in it (`A › B › title`,
    `B › title`) and each enclosing describe block's own title."""
    found, found_calls = set(), calls(path, names)
    describes = [(start, end, title) for kind, title, start, end in found_calls if kind == 'describe']
    for kind, title, start, end in found_calls:
        found.add(title)
        scopes = [d for d in describes if d[0] < start < d[1]]
        names = [d[2] for d in sorted(scopes)] + [title]
        for first in range(len(names) - 1):
            found.add(PATH.join(names[first:]))
    return found


def base_describes(paths):
    """{test file name: {describe title: [the titles of the tests inside it]}} for Base UI test files."""
    out = {}
    for path in paths:
        found_calls = calls(path)
        for kind, title, start, end in found_calls:
            if kind != 'describe':
                continue
            inside = [t for k, t, a, _ in found_calls if k != 'describe' and start < a < end]
            if inside:
                out.setdefault(os.path.basename(path), {})[title] = inside
    return out


def port_titles():
    found = set()
    for path in glob.glob(os.path.join(ROOT, 'tests', '**', '*.cs'), recursive=True) + glob.glob(os.path.join(ROOT, 'tests', '**', '*.razor'), recursive=True):
        if f'{os.sep}bin{os.sep}' in path or f'{os.sep}obj{os.sep}' in path:
            continue
        text = open(path, encoding='utf-8').read()
        for raw in DISPLAY.findall(text):
            title = norm(raw.replace('\\"', '"').replace('\\\\', '\\'))
            found.add(title)
            tagged = PART_PREFIX.match(title)
            if tagged:
                found.update((tagged.group(2), tagged.group(1) + PATH + tagged.group(2)))
        for method in BARE.findall(text):
            found.add(norm(method.replace('_', ' ')))
    scripts = glob.glob(os.path.join(ROOT, 'tests', 'browser', '**', '*.ts'), recursive=True)
    scripts += glob.glob(os.path.join(ROOT, 'src', 'Iodine.Headless.Blazor', 'js', '**', '*.test.ts'), recursive=True)
    names = aliases(scripts)
    for path in scripts:
        found |= ts_tests(path, names)
    return found


STAR = None  # a wildcard token: any text, within one describe level


def tokens(title, abbreviations=False):
    """A title as a token list: its characters, with STAR for each placeholder (and each `…` when asked)."""
    slots = re.compile(PLACEHOLDER.pattern + ('|' + ELLIPSIS.pattern if abbreviations else ''))
    out, position = [], 0
    for m in slots.finditer(title):
        out.extend(title[position:m.start()])
        if not out or out[-1] is not STAR:
            out.append(STAR)
        position = m.end()
    out.extend(title[position:])
    return out


def literal(items):
    """The literal text of a token list: (letters and digits, words)."""
    text = ''.join(' ' if t is STAR else t for t in items)
    if text.startswith('port: '):
        text = text[len('port: '):]
    return sum(c.isalnum() for c in text), len(re.findall(r'[A-Za-z0-9]{2,}', text))


def meet(a, b):
    """Whether a quoted title's token list `a` and a port title's `b` can spell one string. A STAR takes any run of
    characters but never the describe separator `›`; when both lists hold a STAR, a port STAR takes no space, so it stands
    for one value ("Enter", "true") and two templates cannot each swallow the other's words. A search over (position in a,
    position in b)."""
    spaces = STAR not in a
    n, m = len(a), len(b)
    seen, stack = set(), [(0, 0)]
    while stack:
        i, j = stack.pop()
        if (i, j) in seen:
            continue
        seen.add((i, j))
        if i == n and j == m:
            return True
        x = a[i] if i < n else ''
        y = b[j] if j < m else ''
        if x is STAR:
            stack.append((i + 1, j))
            if j < m and y is not STAR and y != '›':
                stack.append((i, j + 1))
        if y is STAR:
            stack.append((i, j + 1))
            if i < n and x is not STAR and x != '›' and (spaces or x != ' '):
                stack.append((i + 1, j))
        if i < n and j < m and x is not STAR and y is not STAR and x == y:
            stack.append((i + 1, j + 1))
    return False


def head(items):
    """The literal text before a token list's first STAR."""
    return ''.join(items[:items.index(STAR)] if STAR in items else items)


def tail(items):
    """The literal text after a token list's last STAR."""
    return ''.join(items[len(items) - items[::-1].index(STAR):] if STAR in items else items)


def compatible(a, b):
    """A cheap filter before meet(): the literal heads agree as far as both go, and so do the literal tails."""
    x, y = head(a), head(b)
    if not (x.startswith(y) or y.startswith(x)):
        return False
    x, y = tail(a), tail(b)
    return x.endswith(y) or y.endswith(x)


def skeleton(title):
    """A template with every placeholder replaced by one mark: two templates that differ only in their placeholders'
    spelling (`$key`, `${key}`, `%s`) have the same skeleton, and match with as little as one word of their own."""
    return PLACEHOLDER.sub('\x00', title)


def enough(items):
    """A pattern resolves only with this much literal text, so "%s", "$name items" or "port: ${title} (${row})" match nothing."""
    letters, words = literal(items)
    return letters >= MIN_LITERAL and words >= 2


def unprefixed(title):
    return title[len('port: '):] if title.startswith('port: ') else title


class Ported:
    """The port's titles; the parametrized ones are also kept as token lists, without a `port: ` prefix."""

    def __init__(self, titles):
        self.titles = titles
        bare = [unprefixed(t) for t in titles]
        self.templates = [items for items in (tokens(t) for t in bare if PLACEHOLDER.search(t)) if enough(items)]
        self.skeletons = {skeleton(t) for t in bare if PLACEHOLDER.search(t)}
        self.everything = [items for items in (tokens(t) for t in bare) if STAR not in items or enough(items)]

    def __contains__(self, title):
        return self.resolves(title)

    def resolves(self, title, previous=None):
        """Whether a quoted title names a port test (rule 1 of the module's docstring). `previous` is the title quoted
        before it in its row, which a title opening with `…` abbreviates ("…with Space" after "opened with Enter")."""
        titles = self.titles
        if title in titles or f'port: {title}' in titles:
            return True
        if any(t.startswith((f'{title} (', f'{title}: ')) for t in titles):
            return True
        leading = ELLIPSIS.match(title)
        if leading:
            rest = title[leading.end():].lstrip()
            if previous is None or not rest:
                return False
            starts = [m.start() for m in re.finditer(r'(?<!\S)\S', previous)][1:] + [len(previous) + 1]
            return any(self.resolves((previous + ' ')[:k] + rest) for k in starts)
        bare = unprefixed(title)
        if PLACEHOLDER.search(bare) and skeleton(bare) in self.skeletons and literal(tokens(bare))[1] >= 1:
            return True
        own = tokens(bare, abbreviations=True)
        if STAR in own and not enough(own):
            return False
        pool = self.everything if STAR in own else self.templates
        return any(compatible(own, p) and meet(own, p) for p in pool)


def mask(segment, found):
    """The segment with its quoted titles and code spans blanked, so their parentheses do not count."""
    chars = list(segment)
    for offset, end, _ in found:
        for k in range(offset, end):
            chars[k] = ' '
    for m in re.finditer(r'`[^`]*`', segment):
        for k in range(m.start(), m.end()):
            chars[k] = ' '
    return ''.join(chars)


def commentary(before):
    """Whether a quote is commentary rather than a citation: a Base UI source comment (`comment: "..."`), or a text quoted
    inside the parenthesis of a row that cites no test (`none (CHANGELOG v1.9.0 "...")`). `before` is the masked row
    before the quote."""
    if re.search(r'\bcomment:?\s*$', before):
        return True
    opened = []
    for k, c in enumerate(before):
        if c == '(':
            opened.append(k)
        elif c == ')' and opened:
            opened.pop()
    return any(re.search(r'\bnone\s*$', before[:k]) for k in opened)


class Row(tuple):
    """A quoted title of a Test: row: (line number, requirement id, layer, title), with `previous`, the last title quoted
    before it in the row that does not open with `…`, and `source`, the last Base UI test file the row names before it."""

    def __new__(cls, number, requirement, layer, title, previous=None, source=None):
        row = super().__new__(cls, (number, requirement, layer, title))
        row.previous, row.source = previous, source
        return row


def rows(path):
    """A Row for every quoted title in a Test: row of the document."""
    out, current = [], None
    for number, line in enumerate(open(path, encoding='utf-8'), 1):
        m = REQ.match(line)
        if m:
            current = m.group(1)
        if 'Test:' not in line or current is None:
            continue
        segment = DOCS.split(line.split('Test:', 1)[1], 1)[0]
        found = quoted(segment)
        masked = mask(segment, found)
        previous = None
        for offset, _, title in found:
            if ' ' in title.strip() and not commentary(masked[:offset]):
                before = segment[:offset]
                tags, sources = LAYER.findall(before), SOURCE.findall(before)
                title = norm(title)
                out.append(Row(number, current, tags[-1] if tags else '-', title, previous, sources[-1] if sources else None))
                if not ELLIPSIS.match(title):
                    previous = title
    return out


def noted(lines, number, title):
    for index, line in enumerate(lines, 1):
        if index == number:
            continue
        flat = norm(line)
        if f'"{title}"' not in flat and title not in (norm(t) for _, _, t in quoted(flat)):
            continue
        lower = line.lower()
        if DATE.search(line) and any(word in lower for word in NOTE_WORDS):
            return True
    return False


def inside(title, source, blocks):
    """The titles inside the Base UI describe block a row quotes: the block of that name in the file the row names, or,
    when the row names no file that has one, the blocks of that name in every file. None when no block has the name."""
    if source in blocks and title in blocks[source]:
        return blocks[source][title]
    found = [t for describes in blocks.values() for t in describes.get(title, ())]
    return found or None


WHOLLY = re.compile(r'Port: withdrawn(?! in part)')
INDEX_ROW = re.compile(r'^\| ([A-Z]{3}-[A-Z0-9]{2,4}-\d{2,3}) \|')


def withdrawn(lines):
    """The requirements the port withdraws whole: `Port: withdrawn` (not `withdrawn in part`) on the requirement's bullet
    line, at the start of a line of its bullet, or in its index row. Their Test: rows need no port test."""
    out, current = set(), None
    for line in lines:
        m = REQ.match(line)
        if m:
            current = m.group(1)
            if WHOLLY.search(line):
                out.add(current)
            continue
        row = INDEX_ROW.match(line)
        if row and WHOLLY.search(line):
            out.add(row.group(1))
        if not line.startswith(' '):
            current = None
        elif current and re.match(r'^\s*(?:```\s*)?Port: withdrawn(?! in part)', line):
            out.add(current)
    return out


def check(path, ported, blocks=None):
    """(quoted titles, [(line, requirement, layer, title)] unresolved) for one document. A quoted Base UI describe block
    (`blocks`, from DESCRIBES) resolves when every title inside it resolves, by rule 1 or by a dated note."""
    if not isinstance(ported, Ported):
        ported = Ported(ported)
    blocks = describes() if blocks is None else blocks
    lines = open(path, encoding='utf-8').read().split('\n')
    gone = withdrawn(lines)
    unresolved, total = [], 0
    for row in rows(path):
        number, requirement, layer, title = row
        total += 1
        if requirement in gone:
            continue
        if ported.resolves(title, row.previous):
            continue
        if title in SUITES and os.path.exists(os.path.join(ROOT, SUITES[title])):
            continue
        if noted(lines, number, title):
            continue
        children = inside(title, row.source, blocks)
        if children and all(ported.resolves(t) or noted(lines, number, t) for t in children):
            continue
        unresolved.append((number, requirement, layer, title))
    return total, unresolved


def describes(path=DESCRIBES):
    if not os.path.exists(path):
        return {}
    return json.load(open(path, encoding='utf-8'))


def write_describes(path=DESCRIBES):
    """Record, from the pinned Base UI (reference/base-ui), every describe block a Test: row quotes by name."""
    files = glob.glob(os.path.join(BASE_UI, '**', '*.test.ts*'), recursive=True)
    files += glob.glob(os.path.join(BASE_UI, '*', 'test', '**', '*.ts*'), recursive=True)
    if not files:
        raise SystemExit(f'no Base UI test files under {os.path.relpath(BASE_UI, ROOT)}; re-create the pin (docs/conventions.md §1)')
    blocks = base_describes(sorted(files))
    quoted_titles = {row[3] for doc in documents() for row in rows(doc)}
    kept = {}
    for name, found in sorted(blocks.items()):
        chosen = {title: found[title] for title in sorted(found) if title in quoted_titles}
        if chosen:
            kept[name] = chosen
    with open(path, 'w', encoding='utf-8') as out:
        json.dump(kept, out, indent=1, ensure_ascii=False, sort_keys=True)
        out.write('\n')
    return sum(len(v) for v in kept.values())


def documents():
    return sorted(glob.glob(os.path.join(ROOT, 'docs', 'components', '*.md')) + glob.glob(os.path.join(ROOT, 'docs', 'architecture', '*.md')))


def allowed(path=ALLOWLIST):
    """The allowlist's entries, (document, requirement, layer, title), in file order; `#` starts a comment line."""
    entries = []
    if not os.path.exists(path):
        return entries
    for line in open(path, encoding='utf-8'):
        line = line.rstrip('\n')
        if not line.strip() or line.startswith('#'):
            continue
        fields = line.split('\t')
        if len(fields) != 4:
            raise ValueError(f'{os.path.relpath(path, ROOT)}: not four tab-separated fields: {line!r}')
        entries.append(tuple(fields))
    return entries


def gate(found, entries):
    """(new, stale): unresolved titles the allowlist does not hold, and allowlist lines that match no unresolved title.
    `found` holds (document, requirement, layer, title) per unresolved occurrence; a title cited twice by one requirement is
    one entry."""
    found, listed = set(found), set(entries)
    return sorted(found - listed), sorted(listed - found)


def main(argv):
    if argv[:1] == ['--write-describes']:
        print(f'{os.path.relpath(DESCRIBES, ROOT)}: {write_describes()} quoted describe blocks')
        return 0
    report = argv[1] if len(argv) >= 2 and argv[0] == '--report' else None
    explicit = [] if report else argv
    paths = [os.path.join(ROOT, p) for p in explicit] if explicit else documents()
    ported, blocks = Ported(port_titles()), describes()
    found, failed = [], 0
    for path in paths:
        total, unresolved = check(path, ported, blocks)
        rel = os.path.relpath(path, ROOT).replace(os.sep, '/')
        failed += len(unresolved)
        found += [(rel, requirement, layer, title) for _, requirement, layer, title in unresolved]
        if report == 'gaps':
            continue
        if report or not explicit:
            if report:
                print(f'{rel}: {total} quoted titles, {len(unresolved)} unresolved')
            continue
        print(f'{rel}: {total} quoted titles, {len(unresolved)} unresolved')
        for number, requirement, layer, title in unresolved:
            print(f'  {rel}:{number} {requirement} [{layer}] "{title}"')
    if report == 'gaps':
        seen = set()
        for entry in found:
            if entry not in seen:
                seen.add(entry)
                print('\t'.join(entry))
        return 0
    if report:
        print(f'total unresolved: {failed}')
        return 0
    if explicit:
        return 1 if failed else 0
    new, stale = gate(found, allowed())
    for entry in new:
        print('unresolved, not in docs/_tools/test_rows.allow: ' + '\t'.join(entry))
    for entry in stale:
        print('in docs/_tools/test_rows.allow, no longer unresolved (remove the line): ' + '\t'.join(entry))
    distinct = len(set(found))
    print(f'{len(paths)} documents; {distinct} unresolved citations, all in the allowlist' if not new and not stale
          else f'{len(new)} new unresolved citations, {len(stale)} stale allowlist lines')
    return 1 if new or stale else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
