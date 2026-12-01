// @vitest-environment node
import { readdirSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { classify, familyFolderName, formatOutputs } from './classify-paths.mjs';

// ADR 11 section 1: which L4 specs a pull request runs. The family list is the stems of docs/components/*.md and the
// spec list is the files of tests/browser at the PR's head; both are inputs so the rule is testable without a checkout.
const families = ['tabs', 'alert-dialog', 'checkbox', 'checkbox-group', 'button', 'otp-field'];
const specFiles = [
  'tests/browser/alert-dialog.spec.ts',
  'tests/browser/checkbox-group.spec.ts',
  'tests/browser/checkbox.spec.ts',
  'tests/browser/harness.spec.ts',
  'tests/browser/smoke.spec.ts',
  'tests/browser/tabs.indicator.spec.ts',
  'tests/browser/tabs.spec.ts',
];

const run = (changed, extra = {}) => classify({ changed, labels: [], event: 'pull_request', families, specFiles, ...extra });

describe('family folder names', () => {
  it('turns a document stem into the PascalCase folder of ADR 08', () => {
    expect(familyFolderName('tabs')).toBe('Tabs');
    expect(familyFolderName('alert-dialog')).toBe('AlertDialog');
    expect(familyFolderName('otp-field')).toBe('OtpField');
  });
});

describe('scoped L4', () => {
  it('a change confined to one family folder runs that family\'s specs in both modes', () => {
    const result = run(['src/Iodine.Headless/Tabs/TabsRoot.cs', 'src/Iodine.Headless/Tabs/TabsList.cs']);
    expect(result.l4).toBe('scoped');
    expect(result.families).toEqual(['tabs']);
    expect(result.specs).toEqual(['tests/browser/tabs.indicator.spec.ts', 'tests/browser/tabs.spec.ts']);
    expect(result.runL4).toBe(true);
  });

  it('a change confined to one family\'s spec files runs those specs', () => {
    const result = run(['tests/browser/alert-dialog.spec.ts']);
    expect(result.l4).toBe('scoped');
    expect(result.families).toEqual(['alert-dialog']);
    expect(result.specs).toEqual(['tests/browser/alert-dialog.spec.ts']);
  });

  it('matches a spec to its family by the name before the first dot, so checkbox does not claim checkbox-group', () => {
    expect(run(['tests/browser/checkbox.spec.ts']).specs).toEqual(['tests/browser/checkbox.spec.ts']);
    expect(run(['src/Iodine.Headless/CheckboxGroup/CheckboxGroupRoot.cs']).specs).toEqual(['tests/browser/checkbox-group.spec.ts']);
  });

  // Audit 2026-12-01 (F1): a spec whose name joins the family to the rest with `-` (select-nav.spec.ts,
  // menu-figures.spec.ts, button-behavior.spec.ts) belonged to no family, so a family change never ran it.
  it('matches a spec to the longest family name that its file name starts with, followed by a dot or a hyphen', () => {
    const withSelect = {
      families: [...families, 'select', 'menu', 'menubar', 'toggle', 'toggle-group'],
      specFiles: [
        ...specFiles,
        'tests/browser/select.spec.ts',
        'tests/browser/select-nav.spec.ts',
        'tests/browser/select-form.spec.ts',
        'tests/browser/menu-figures.spec.ts',
        'tests/browser/menubar.spec.ts',
        'tests/browser/button-behavior.spec.ts',
        'tests/browser/toggle-group.spec.ts',
        'tests/browser/scroll-lock.spec.ts',
      ],
    };
    expect(run(['src/Iodine.Headless/Select/SelectRoot.cs'], withSelect).specs).toEqual([
      'tests/browser/select-form.spec.ts',
      'tests/browser/select-nav.spec.ts',
      'tests/browser/select.spec.ts',
    ]);
    expect(run(['tests/browser/select-nav.spec.ts'], withSelect)).toMatchObject({ l4: 'scoped', families: ['select'] });
    expect(run(['src/Iodine.Headless/Menubar/Menubar.cs'], withSelect).specs).toEqual(['tests/browser/menubar.spec.ts']);
    expect(run(['tests/browser/menu-figures.spec.ts'], withSelect).families).toEqual(['menu']);
    expect(run(['tests/browser/button-behavior.spec.ts'], withSelect).families).toEqual(['button']);
    expect(run(['tests/browser/toggle-group.spec.ts'], withSelect).families).toEqual(['toggle-group']);
    // A hyphenated name that starts with no family stays a harness spec.
    expect(run(['tests/browser/scroll-lock.spec.ts'], withSelect)).toMatchObject({ families: [], specs: ['tests/browser/scroll-lock.spec.ts'] });
  });

  it('several families run all of their specs', () => {
    const result = run(['src/Iodine.Headless/Tabs/TabsRoot.cs', 'src/Iodine.Headless/AlertDialog/AlertDialogRoot.cs']);
    expect(result.l4).toBe('scoped');
    expect(result.families).toEqual(['alert-dialog', 'tabs']);
    expect(result.specs).toEqual(['tests/browser/alert-dialog.spec.ts', 'tests/browser/tabs.indicator.spec.ts', 'tests/browser/tabs.spec.ts']);
  });

  it('a harness spec runs by itself', () => {
    const result = run(['tests/browser/harness.spec.ts']);
    expect(result.l4).toBe('scoped');
    expect(result.families).toEqual([]);
    expect(result.specs).toEqual(['tests/browser/harness.spec.ts']);
  });

  it('a family with no spec yet is scoped and has nothing to run', () => {
    const result = run(['src/Iodine.Headless/Button/Button.cs']);
    expect(result.l4).toBe('scoped');
    expect(result.specs).toEqual([]);
    expect(result.runL4).toBe(false);
  });

  it('files that cannot change a browser result do not widen a family change', () => {
    const result = run([
      'src/Iodine.Headless/Tabs/TabsRoot.cs',
      'tests/Iodine.Headless.Tests/Tabs/TabsRootTests.cs',
      'tests/Iodine.Headless.Tests.Components/Tabs/TabsRootRenderTests.cs',
      'src/Iodine.Headless/Tabs/CONTEXT.md',
    ]);
    expect(result.l4).toBe('scoped');
    expect(result.families).toEqual(['tabs']);
  });
});

describe('dependent families', () => {
  // Settled by the orchestrator 2026-10-27 (M4 track 9): AlertDialog's parts are sealed shells over the behaviours in
  // Dialog/, so a change there also runs the AlertDialog specs; the dependence runs one way.
  const withDialog = { families: [...families, 'dialog'], specFiles: [...specFiles, 'tests/browser/dialog.spec.ts'] };

  it('a change under the Dialog folder also runs the AlertDialog specs, and not the other way round', () => {
    const shared = run(['src/Iodine.Headless/Dialog/DialogPopupBehavior.cs'], withDialog);
    expect(shared.l4).toBe('scoped');
    expect(shared.families).toEqual(['alert-dialog', 'dialog']);
    expect(shared.specs).toEqual(['tests/browser/alert-dialog.spec.ts', 'tests/browser/dialog.spec.ts']);

    expect(run(['src/Iodine.Headless/AlertDialog/AlertDialogRoot.cs'], withDialog).specs).toEqual(['tests/browser/alert-dialog.spec.ts']);
    expect(run(['tests/browser/dialog.spec.ts'], withDialog).specs).toEqual(['tests/browser/dialog.spec.ts']);
  });

  // ADR 11 Amendments 2026-10-29's dependents rule (M5 track 7, issue 194): ContextMenu's parts are sealed shells over the
  // behaviours in Menu/ (decision 12 of the M5 plan), so a change there also runs the ContextMenu spec; one way.
  it('a change under the Menu folder also runs the ContextMenu spec, and not the other way round', () => {
    const withMenu = {
      families: [...families, 'menu', 'context-menu'],
      specFiles: [...specFiles, 'tests/browser/menu.root.spec.ts', 'tests/browser/menu.helpers.ts', 'tests/browser/context-menu.spec.ts'],
    };
    const shared = run(['src/Iodine.Headless/Menu/MenuPopupBehavior.cs'], withMenu);
    expect(shared.l4).toBe('scoped');
    expect(shared.families).toEqual(['context-menu', 'menu']);
    expect(shared.specs).toContain('tests/browser/context-menu.spec.ts');
    expect(shared.specs).toContain('tests/browser/menu.root.spec.ts');

    expect(run(['src/Iodine.Headless/ContextMenu/ContextMenuTrigger.cs'], withMenu).specs).toEqual(['tests/browser/context-menu.spec.ts']);
  });

  // Design point 4 (a) of M5 track 8 (issue 195; settled by the orchestrator 2026-11-11): Menubar's menus are Menu's own
  // parts and its branches are Menu's code, so a change under the Menu folder also runs the Menubar spec; one way.
  it('a change under the Menu folder also runs the Menubar spec, and not the other way round', () => {
    const withMenu = {
      families: [...families, 'menu', 'context-menu', 'menubar'],
      specFiles: [...specFiles, 'tests/browser/menu.root.spec.ts', 'tests/browser/context-menu.spec.ts', 'tests/browser/menubar.spec.ts'],
    };
    const shared = run(['src/Iodine.Headless/Menu/MenuTriggerBehavior.cs'], withMenu);
    expect(shared.families).toEqual(['context-menu', 'menu', 'menubar']);
    expect(shared.specs).toContain('tests/browser/menubar.spec.ts');

    expect(run(['src/Iodine.Headless/Menubar/Menubar.cs'], withMenu).specs).toEqual(['tests/browser/menubar.spec.ts']);
  });

  // Deliverable 10 of M5 track 11 (issue 196; the AlertDialog precedent, ADR 11 Amendments 2026-10-29): Autocomplete's parts
  // are sealed shells over the behaviours in Combobox/ (decision 12 of the M5 plan), so a change there also runs the
  // Autocomplete spec; one way.
  it('a change under the Combobox folder also runs the Autocomplete spec, and not the other way round', () => {
    const withCombobox = {
      families: [...families, 'combobox', 'autocomplete'],
      specFiles: [...specFiles, 'tests/browser/combobox.root-a.spec.ts', 'tests/browser/combobox.helpers.ts', 'tests/browser/autocomplete.spec.ts'],
    };
    const shared = run(['src/Iodine.Headless/Combobox/ComboboxStore.cs'], withCombobox);
    expect(shared.l4).toBe('scoped');
    expect(shared.families).toEqual(['autocomplete', 'combobox']);
    expect(shared.specs).toContain('tests/browser/autocomplete.spec.ts');
    expect(shared.specs).toContain('tests/browser/combobox.root-a.spec.ts');

    expect(run(['src/Iodine.Headless/Autocomplete/AutocompleteRoot.cs'], withCombobox).specs).toEqual(['tests/browser/autocomplete.spec.ts']);
  });

  // M6 track 8a (issue 279; decision 20 (a) of the M6 plan, chosen by the user 2026-11-18; ADR 11 Amendments 2026-10-29's
  // dependents rule): Drawer's parts are sealed shells and own types over the behaviours in Dialog/, so a change there also
  // runs the Drawer specs beside AlertDialog's; one way.
  it('a change under the Dialog folder also runs the Drawer specs, and not the other way round', () => {
    const withDrawer = {
      families: [...families, 'dialog', 'drawer'],
      specFiles: [...specFiles, 'tests/browser/dialog.spec.ts', 'tests/browser/drawer.spec.ts', 'tests/browser/drawer.swipe.spec.ts'],
    };
    const shared = run(['src/Iodine.Headless/Dialog/DialogStore.cs'], withDrawer);
    expect(shared.l4).toBe('scoped');
    expect(shared.families).toEqual(['alert-dialog', 'dialog', 'drawer']);
    expect(shared.specs).toContain('tests/browser/drawer.spec.ts');
    expect(shared.specs).toContain('tests/browser/drawer.swipe.spec.ts');
    expect(shared.specs).toContain('tests/browser/alert-dialog.spec.ts');

    expect(run(['src/Iodine.Headless/Drawer/DrawerRoot.cs'], withDrawer).specs).toEqual([
      'tests/browser/drawer.spec.ts',
      'tests/browser/drawer.swipe.spec.ts',
    ]);
  });
});

describe('full L4', () => {
  it.each([
    'src/Iodine.Headless/Rendering/PartBase.cs',
    'src/Iodine.Headless/Store/Store.cs',
    'src/Iodine.Headless/Events/ChangeEventDetails.cs',
    'src/Iodine.Headless/Interop/TwinBase.cs',
    'src/Iodine.Headless/js/twin.ts',
    'src/Iodine.Headless/Iodine.Headless.csproj',
    'src/Iodine.Headless.Generators/PartStateGenerator.cs',
    'tests/Iodine.Headless.Fixtures/Program.cs',
    'tests/Iodine.Headless.Fixtures.Client/FixtureCatalog.cs',
    'tests/browser/helpers/navigation.ts',
    'tests/browser/wasm-warmup.setup.ts',
    'playwright.config.ts',
    'package.json',
    'package-lock.json',
    'global.json',
    'Directory.Build.props',
    'Directory.Packages.props',
    '.editorconfig',
    '.github/workflows/ci.yml',
    '.github/actions/browser-tests/action.yml',
  ])('a shared path forces it: %s', (path) => {
    const result = run([path]);
    expect(result.l4).toBe('full');
    expect(result.specs).toEqual([]);
    expect(result.runL4).toBe(true);
  });

  it('a path nobody classified forces it, so a new folder is never silently skipped', () => {
    expect(run(['src/Iodine.Headless/Frobnicate/Frob.cs']).l4).toBe('full');
  });

  it('a family folder and a shared folder together are full L4 (the synthetic pull request of issue 22)', () => {
    const result = run(['src/Iodine.Headless/Tabs/TabsRoot.cs', 'src/Iodine.Headless/Rendering/PartBase.cs']);
    expect(result.l4).toBe('full');
    expect(result.runL4).toBe(true);
  });

  it('a family spec and a shared helper together are full L4', () => {
    expect(run(['tests/browser/tabs.spec.ts', 'tests/browser/helpers/test.ts']).l4).toBe('full');
  });

  it('the full-l4 label forces it, even on a documents-only change', () => {
    const result = run(['docs/README.md'], { labels: ['full-l4'] });
    expect(result.l4).toBe('full');
    expect(result.docs).toBe(true);
    expect(result.code).toBe(false);
  });

  it('other labels change nothing', () => {
    expect(run(['docs/README.md'], { labels: ['verification', 'track'] }).l4).toBe('none');
  });

  it('a push to main runs everything, whatever changed', () => {
    const result = run(['docs/README.md'], { event: 'push' });
    expect(result.l4).toBe('full');
    expect(result).toMatchObject({ docs: true, code: true });
  });

  it('a push to main runs every job even when the diff is unavailable (a new branch has no earlier commit)', () => {
    expect(run([], { event: 'push' })).toMatchObject({ docs: true, code: true, l4: 'full', runL4: true });
  });
});

describe('no L4', () => {
  it('a documents-only change runs only docs-lint', () => {
    const result = run(['docs/components/tabs.md', 'docs/decisions/11-continuous-integration.md']);
    expect(result).toMatchObject({ docs: true, code: false, l4: 'none', runL4: false, specs: [] });
  });

  it('a change confined to the L1, L2 and generator test projects needs no browser run', () => {
    const result = run([
      'tests/Iodine.Headless.Tests/Store/StoreTests.cs',
      'tests/Iodine.Headless.Tests.Components/Rendering/RenderPipelineTests.cs',
      'tests/Iodine.Headless.Tests.Generators/PartState/PartStateGeneratorTests.cs',
    ]);
    expect(result).toMatchObject({ docs: false, code: true, l4: 'none', runL4: false });
  });

  it('a change confined to samples/ runs build-and-test, which builds the sample application, and needs no browser run', () => {
    const result = run([
      'samples/Iodine.Headless.Demo/Program.cs',
      'samples/Iodine.Headless.Demo.Client/Demos/MeterDemo.razor.css',
      'samples/README.md',
    ]);
    expect(result).toMatchObject({ docs: false, code: true, l4: 'none', runL4: false });
  });

  it('samples/ next to a family change leaves the scope at that family', () => {
    const result = run(['samples/Iodine.Headless.Demo.Client/Demos/ButtonDemo.razor', 'src/Iodine.Headless/Button/Button.cs']);
    expect(result).toMatchObject({ code: true, l4: 'scoped', families: ['button'] });
  });

  it('a Markdown file outside docs/ still counts as code for build-and-test but not for L4', () => {
    expect(run(['README.md'])).toMatchObject({ docs: false, code: true, l4: 'none' });
  });

  it('an empty change set has nothing to run', () => {
    expect(run([])).toMatchObject({ docs: false, code: false, l4: 'none', runL4: false });
  });

  it('documents and a family change together run docs-lint and the family\'s specs', () => {
    const result = run(['docs/components/tabs.md', 'src/Iodine.Headless/Tabs/TabsRoot.cs']);
    expect(result).toMatchObject({ docs: true, code: true, l4: 'scoped', families: ['tabs'] });
  });
});

// Audit 2026-12-01 (F1), on the repository's own tree: a family folder holds behaviours other families are built on
// (Button/ButtonBehavior.cs, Field/CheckableFieldBehavior.cs, Collapsible/CollapsiblePanelBehavior.cs), and a family's
// specs may be named with a hyphen. PRs 403 and 408 changed Select only and ran select.spec.ts alone, without the five
// select-*.spec.ts files.
describe('the repository tree', () => {
  const root = fileURLToPath(new URL('../..', import.meta.url));
  const repository = () => ({
    families: readdirSync(join(root, 'docs/components'))
      .filter((file) => file.endsWith('.md'))
      .map((file) => file.slice(0, -'.md'.length)),
    specFiles: readdirSync(join(root, 'tests/browser'))
      .filter((file) => file.endsWith('.spec.ts'))
      .map((file) => `tests/browser/${file}`),
  });
  const runTree = (changed) => classify({ changed, labels: [], event: 'pull_request', ...repository() });

  it('a change under Select/ runs every Select spec, select-nav.spec.ts among them', () => {
    const result = runTree(['src/Iodine.Headless/Select/SelectRoot.cs']);
    expect(result.l4).toBe('scoped');
    for (const spec of ['select.spec.ts', 'select-aligned.spec.ts', 'select-form.spec.ts', 'select-lifecycle.spec.ts', 'select-nav.spec.ts', 'select-press.spec.ts']) {
      expect(result.specs).toContain(`tests/browser/${spec}`);
    }
  });

  it('a change under Menu/ runs menu-figures.spec.ts', () => {
    expect(runTree(['src/Iodine.Headless/Menu/MenuRoot.cs']).specs).toContain('tests/browser/menu-figures.spec.ts');
  });

  it('a change to Button/ButtonBehavior.cs runs the specs of the families built on it', () => {
    const result = runTree(['src/Iodine.Headless/Button/ButtonBehavior.cs']);
    expect(result.l4).toBe('scoped');
    for (const family of ['button', 'tabs', 'radio', 'navigation-menu', 'toggle', 'checkbox', 'switch', 'collapsible', 'accordion', 'select', 'menu', 'dialog', 'alert-dialog']) {
      expect(result.families).toContain(family);
    }
    expect(result.specs).toContain('tests/browser/button-behavior.spec.ts');
    expect(result.specs).toContain('tests/browser/tabs.spec.ts');
    expect(result.specs).toContain('tests/browser/navigation-menu.spec.ts');
  });

  it('a change to Collapsible/CollapsiblePanelBehavior.cs runs accordion.spec.ts', () => {
    const result = runTree(['src/Iodine.Headless/Collapsible/CollapsiblePanelBehavior.cs']);
    expect(result.specs).toContain('tests/browser/collapsible.spec.ts');
    expect(result.specs).toContain('tests/browser/accordion.spec.ts');
  });

  // A spec also covers the families its fixtures render: toolbar.spec.ts's Switch block renders a SwitchRoot inside a
  // ToolbarRoot, though nothing under Toolbar/ uses Switch's types.
  it('a change under Switch/ runs toolbar.spec.ts, whose fixtures render a switch in a toolbar', () => {
    const result = runTree(['src/Iodine.Headless/Switch/SwitchRoot.cs']);
    expect(result.specs).toContain('tests/browser/switch.spec.ts');
    expect(result.specs).toContain('tests/browser/toolbar.spec.ts');
  });

  it('a change to Field/CheckableFieldBehavior.cs runs the checkable families\' specs', () => {
    const result = runTree(['src/Iodine.Headless/Field/CheckableFieldBehavior.cs']);
    for (const family of ['field', 'checkbox', 'checkbox-group', 'switch', 'radio', 'radio-group']) {
      expect(result.families).toContain(family);
    }
  });
});

describe('workflow outputs', () => {
  it('writes the keys the workflow reads, with specs space-separated and empty for full L4', () => {
    const scoped = formatOutputs(run(['src/Iodine.Headless/Tabs/TabsRoot.cs']));
    expect(scoped).toBe(
      [
        'docs=false',
        'code=true',
        'l4=scoped',
        'run-l4=true',
        'families=tabs',
        'specs=tests/browser/tabs.indicator.spec.ts tests/browser/tabs.spec.ts',
      ].join('\n') + '\n',
    );
    const full = formatOutputs(run(['playwright.config.ts']));
    expect(full).toContain('l4=full\n');
    expect(full).toContain('specs=\n');
  });
});
