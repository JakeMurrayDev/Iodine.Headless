#!/usr/bin/env python3
"""Unit tests of test_rows.py. Run from the repo root: python3 docs/_tools/test_rows_tests.py"""
import os, sys, tempfile, textwrap, unittest

sys.path.insert(0, os.path.dirname(__file__))
import test_rows as tr  # noqa: E402


def titles(segment):
    return [title for _, _, title in tr.quoted(segment)]


class Quoted(unittest.TestCase):
    def test_plain_titles_and_a_skipped_code_span(self):
        segment = ' [L2] `Foo.test.tsx` "renders a div", "has "no" quotes in `code`" (`"not a title"`).'
        self.assertEqual(titles(segment), ['renders a div', 'has "no" quotes in `code`'])

    def test_an_escaped_quote_belongs_to_the_title(self):
        segment = ' [L2] "mode=\\"%s\\": uses the locale", "has role=\\"presentation\\" and defaults to horizontal".'
        self.assertEqual(titles(segment), ['mode="%s": uses the locale', 'has role="presentation" and defaults to horizontal'])

    def test_nested_quotes_after_a_space_or_an_equals_sign(self):
        segment = (' [L2] "should pass "name" and "value" as part of the event.target", '
                   '"sets aria-orientation="$orientation"" (both values), "is "none"".')
        self.assertEqual(titles(segment), ['should pass "name" and "value" as part of the event.target',
                                           'sets aria-orientation="$orientation"', 'is "none"'])

    def test_a_title_ending_in_a_space_closes_before_the_next_space(self):
        self.assertEqual(titles(' suite "activates the highlighted item with  " (Space).'), ['activates the highlighted item with  '])

    def test_offsets_span_the_quotes(self):
        segment = 'x "a b" y'
        (offset, end, _), = tr.quoted(segment)
        self.assertEqual(segment[offset:end], '"a b"')


class Commentary(unittest.TestCase):
    def kept(self, segment):
        found = tr.quoted(segment)
        masked = tr.mask(segment, found)
        return [title for offset, _, title in found if not tr.commentary(masked[:offset])]

    def test_a_quoted_source_comment_is_not_a_citation(self):
        self.assertEqual(self.kept(' [L4] "closes when pressing escape" (browser-only, comment "requires :focus-visible check").'),
                         ['closes when pressing escape'])
        self.assertEqual(self.kept(' [L2] "keeps the popup mounted" (comment: "The controlled close never runs `onValueChange`").'),
                         ['keeps the popup mounted'])

    def test_quotes_inside_the_parenthesis_of_a_row_with_no_test_are_not_citations(self):
        self.assertEqual(self.kept(' none (CHANGELOG v1.9.0 "Stop incrementing when disabled (#5435)"); [L2] "a cited title".'),
                         ['a cited title'])

    def test_parentheses_inside_titles_and_code_spans_do_not_count(self):
        segment = ' none (`x )y` "quoted inside none") [L2] "has (none (parens" and "next title"'
        self.assertEqual(self.kept(segment), ['has (none (parens', 'next title'])


class Patterns(unittest.TestCase):
    def setUp(self):
        self.ported = tr.Ported({
            'opens with ${key} without activating an item',
            'port: does not toggle when the %s is disabled',
            'normalizes aria attributes when $label',
            'port: a close kept mounted keeps data-ending-style until Unmount()${suffix}',
            'starts each opening once (controlled=${controlled}, keepMounted=${keepMounted}, defaultOpen=${defaultOpen})',
            'keeps focus on the trigger when opened with Enter',
            'keeps focus on the trigger when opened with Space',
            'passes disabled state to className (Slider)',
            '$name',
            '${triggerMode} triggers',
            '${title} (${delay} ms added on Server)',
            '$component handle ignores openWithPayload() with a warning while detached',
            'prop: delay › symmetric number',
            'symmetric number',
        })

    def test_exact_titles_with_a_port_prefix_or_a_family_half(self):
        self.assertTrue(self.ported.resolves('symmetric number'))
        self.assertTrue(self.ported.resolves('passes disabled state to className'))
        self.assertFalse(self.ported.resolves('passes disabled state'))

    def test_a_quoted_expansion_matches_a_port_template(self):
        self.assertTrue(self.ported.resolves('opens with Enter without activating an item'))
        self.assertTrue(self.ported.resolves('does not toggle when the root is disabled'))
        self.assertTrue(self.ported.resolves('normalizes aria attributes when value is NaN'))
        self.assertTrue(self.ported.resolves('port: a close kept mounted keeps data-ending-style until Unmount()'))

    def test_two_templates_match_when_only_their_placeholders_differ(self):
        self.assertTrue(self.ported.resolves('opens with %s without activating an item'))
        self.assertTrue(self.ported.resolves('starts each opening once (controlled=$controlled, keepMounted=$keepMounted, defaultOpen=$defaultOpen)'))
        self.assertTrue(self.ported.resolves('starts each opening once (… defaultOpen=true)'))

    def test_templates_with_too_little_literal_text_match_nothing(self):
        self.assertFalse(self.ported.resolves('does not re-render inactive triggers'))
        self.assertFalse(self.ported.resolves('%s'))
        self.assertFalse(self.ported.resolves('anything at all (25 ms added) with %s'))

    def test_a_part_prefixed_display_name_is_also_its_title(self):
        with tempfile.TemporaryDirectory() as root:
            os.makedirs(os.path.join(root, 'tests', 'X'))
            with open(os.path.join(root, 'tests', 'X', 'PartTests.cs'), 'w') as handle:
                handle.write('[Fact(DisplayName = "<Toast.Title /> renders the toast title by default")]\n')
            saved, tr.ROOT = tr.ROOT, root
            try:
                found = tr.port_titles()
            finally:
                tr.ROOT = saved
        self.assertIn('renders the toast title by default', found)
        self.assertIn('<Toast.Title /> › renders the toast title by default', found)

    def test_identical_short_templates_match(self):
        ported = tr.Ported({'prop: ${prop}', '$a $b'})
        self.assertTrue(ported.resolves('prop: $prop'))
        self.assertFalse(ported.resolves('%s %s'))

    def test_two_templates_cannot_each_swallow_the_others_words(self):
        self.assertFalse(self.ported.resolves('opens on the selected item with %s'))

    def test_abbreviations(self):
        self.assertTrue(self.ported.resolves('starts each opening once (…)'))
        self.assertTrue(self.ported.resolves('keeps focus on the trigger when opened…'))
        self.assertTrue(self.ported.resolves('…with Space', previous='keeps focus on the trigger when opened with Enter'))
        self.assertFalse(self.ported.resolves('…with Space'))
        self.assertFalse(self.ported.resolves('…with ArrowDown', previous='keeps focus on the trigger when opened with Enter'))

    def test_a_describe_path_matches_the_port_path_and_not_a_bare_leaf_elsewhere(self):
        self.assertTrue(self.ported.resolves('prop: delay › symmetric number'))
        self.assertFalse(self.ported.resolves('prop: delay › open with close 0'))


class TypeScriptFiles(unittest.TestCase):
    def test_titles_paths_aliases_and_helpers(self):
        source = textwrap.dedent('''
            export const touchTest = test.extend<{ touchPage: Page }>({});
            const cases = [
              { key: 'a', title: 'an object title' },
              { key: 'b', title: 'another object title' },
            ];
            function perDelay(title: string, body: () => Promise<void>): void {
              test(`${title} (${delay} ms added on Server)`, body);
            }
            test.describe('outer', () => {
              describe.each([1, 2])('inner $n', () => {
                it('leaf one', () => {});
                it.each([1])('leaf $x', () => {});
              });
              touchTest('touch title', async () => {});
              for (const [title, value] of [
                ['first looped title', 1],
                // a comment between rows
                ['second looped title', 2],
              ] as const) {
                test(title, async () => {});
              }
              for (const touch of [false, true]) {
                test(touch ? 'a touch choice' : 'a mouse choice', () => {});
                const title = touch
                  ? 'a declared touch choice'
                  : 'a declared mouse choice';
                test(title, () => {});
              }
              for (const { key, title } of cases) {
                it(title, () => {});
              }
              perDelay('port: a delayed title', async () => {});
              test.skip('skipped title', () => {});
            });
        ''')
        with tempfile.NamedTemporaryFile('w', suffix='.spec.ts', delete=False) as handle:
            handle.write(source)
        try:
            names = tr.aliases([handle.name])
            self.assertEqual(names, {'touchTest', 'perDelay'})
            found = tr.ts_tests(handle.name, names)
        finally:
            os.unlink(handle.name)
        for title in ('outer', 'inner $n', 'leaf one', 'leaf $x', 'touch title', 'port: a delayed title', 'skipped title',
                      'outer › inner $n › leaf one', 'inner $n › leaf one', 'outer › touch title',
                      'first looped title', 'outer › second looped title', 'an object title', 'another object title',
                      'a touch choice', 'a mouse choice', 'a declared touch choice', 'a declared mouse choice'):
            self.assertIn(title, found)


class Documents(unittest.TestCase):
    def write(self, text):
        handle = tempfile.NamedTemporaryFile('w', suffix='.md', delete=False)
        handle.write(textwrap.dedent(text))
        handle.close()
        self.addCleanup(os.unlink, handle.name)
        return handle.name

    def test_rows_layers_sources_and_previous_titles(self):
        path = self.write('''
            - **ABC-KEY-01** — MUST do it.
              Source: `x.ts`. Test: [L2] `Foo.test.tsx` "first title", "…second title"; [L4] `Bar.test.tsx` "third title". Docs: "not a title here".
        ''')
        rows = tr.rows(path)
        self.assertEqual([row[1:] for row in rows], [('ABC-KEY-01', 'L2', 'first title'), ('ABC-KEY-01', 'L2', '…second title'),
                                                    ('ABC-KEY-01', 'L4', 'third title')])
        self.assertEqual([row.previous for row in rows], [None, 'first title', 'first title'])
        self.assertEqual([row.source for row in rows], ['Foo.test.tsx', 'Foo.test.tsx', 'Bar.test.tsx'])

    def test_notes_and_describe_blocks(self):
        path = self.write('''
            - **ABC-KEY-01** — MUST do it.
              Source: `x.ts`. Test: [L2] `Foo.test.tsx` "renamed title", "a describe block", "an ignored comment", "a gap title".
              Note 2026-12-02 (the triage): "renamed title" runs as "the port's title" (L2 `FooTests.cs`).
              Note 2026-12-02 (the triage): "an ignored comment" is not a test title: it is a comment in Base UI's test.
        ''')
        blocks = {'Foo.test.tsx': {'a describe block': ['child one', 'child two']}}
        total, unresolved = tr.check(path, tr.Ported({'child one', 'child two'}), blocks)
        self.assertEqual(total, 4)
        self.assertEqual([u[3] for u in unresolved], ['a gap title'])
        total, unresolved = tr.check(path, tr.Ported({'child one'}), blocks)
        self.assertEqual([u[3] for u in unresolved], ['a describe block', 'a gap title'])

    def test_a_wholly_withdrawn_requirement_is_not_checked(self):
        path = self.write('''
            - **ABC-KEY-01** — MUST do it. Port: withdrawn (ADR 02).
              Source: `x.ts`. Test: [L2] "first gap".
            - **ABC-KEY-02** — MUST do it.
              Source: `x.ts`. Test: [L2] "second gap".
              Port: withdrawn (chosen by the user 2026-11-03).
            - **ABC-KEY-03** — MUST do it. Port: withdrawn in part (the second clause).
              Source: `x.ts`. Test: [L2] "third gap".
            - **ABC-KEY-04** — MUST do it.
              Source: `x.ts`. Test: [L2] "fourth gap".

            | ID | Level | Summary |
            |---|---|---|
            | ABC-KEY-04 | MUST | It. Port: withdrawn (ADR 06 Amendments 2026-10-26) |
        ''')
        self.assertEqual([u[3] for u in tr.check(path, tr.Ported(set()), {})[1]], ['third gap'])

    def test_a_restated_title_is_noted(self):
        path = self.write('''
            - **ABC-KEY-01** — MUST do it.
              Source: `x.ts`. Test: [L2] "allows `null` value".
              Port note 2026-10-23: "allows `null` value" is restated as the port title "port: a null value selects nothing".
        ''')
        self.assertEqual(tr.check(path, tr.Ported(set()), {})[1], [])

    def test_a_note_needs_a_date_and_a_note_word(self):
        path = self.write('''
            - **ABC-KEY-01** — MUST do it.
              Source: `x.ts`. Test: [L2] "first title", "second title".
              Note: "first title" runs as "something" (no date).
              Note 2026-12-02: "second title" is mentioned here.
        ''')
        self.assertEqual([u[3] for u in tr.check(path, tr.Ported(set()), {})[1]], ['first title', 'second title'])


class Allowlist(unittest.TestCase):
    def test_parsing_and_the_gate(self):
        handle = tempfile.NamedTemporaryFile('w', suffix='.allow', delete=False)
        handle.write('# comment\n\ndocs/a.md\tABC-KEY-01\tL2\ta gap\ndocs/a.md\tABC-KEY-02\tL4\ta ported gap\n')
        handle.close()
        self.addCleanup(os.unlink, handle.name)
        entries = tr.allowed(handle.name)
        self.assertEqual(entries, [('docs/a.md', 'ABC-KEY-01', 'L2', 'a gap'), ('docs/a.md', 'ABC-KEY-02', 'L4', 'a ported gap')])
        found = [('docs/a.md', 'ABC-KEY-01', 'L2', 'a gap'), ('docs/a.md', 'ABC-KEY-01', 'L2', 'a gap'),
                 ('docs/b.md', 'DEF-API-01', 'L1', 'a new gap')]
        new, stale = tr.gate(found, entries)
        self.assertEqual(new, [('docs/b.md', 'DEF-API-01', 'L1', 'a new gap')])
        self.assertEqual(stale, [('docs/a.md', 'ABC-KEY-02', 'L4', 'a ported gap')])

    def test_a_malformed_line_is_an_error(self):
        handle = tempfile.NamedTemporaryFile('w', suffix='.allow', delete=False)
        handle.write('docs/a.md ABC-KEY-01 L2 spaces not tabs\n')
        handle.close()
        self.addCleanup(os.unlink, handle.name)
        with self.assertRaises(ValueError):
            tr.allowed(handle.name)


if __name__ == '__main__':
    unittest.main()
