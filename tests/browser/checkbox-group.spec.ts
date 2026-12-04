import { type Locator } from '@playwright/test';
import { test, expect, fixtureUrl, gotoFixture, type Page, type RenderMode } from './helpers';

// The [L4] rows of docs/components/checkbox-group.md, and the L4 clauses of its L2 rows, on CheckboxGroup and its member
// and parent boxes, with Field, Field.Error and Form. Titles are Base UI's (checkbox-group/CheckboxGroup.test.tsx, and
// CheckboxRoot.test.tsx's group titles); "port:" titles assert the per-mode rows of checkbox-group §9 (CKG-STA-11,
// CKG-ARIA-03, CKG-ARIA-06). The FormData titles run on native forms (the Form Base UI renders around them takes no part
// in what they assert). The portal titles are open to M4 (dated notes on CKG-STR-02, CKG-FRM-03/06, CKG-FOC-02).

/** Opens the field fixture and waits until every listed box has its behaviors attached. */
async function gotoGroups(page: Page, mode: RenderMode): Promise<Locator> {
  const fixture = await gotoFixture(page, mode, 'checkbox-group-field');
  await expect(fixture).toHaveAttribute('data-attached', 'true');
  return fixture;
}

/** A barrier: clicks the fixture's sync button and waits for C# to count it (checkbox.spec.ts). */
async function settle(fixture: Locator): Promise<void> {
  const before = Number(await fixture.getAttribute('data-sync'));
  await fixture.locator('[data-sync-button]').evaluate((element) => (element as HTMLElement).click());
  await expect(fixture).toHaveAttribute('data-sync', String(before + 1));
}

function box(container: Locator, testId: string): Locator {
  return container.locator(`[data-testid="${testId}"]`);
}

/** The ids of the elements inside a case, in document order. */
async function idsIn(container: Locator): Promise<string[]> {
  return container.evaluate((node) => Array.from(node.querySelectorAll('[id]'), (element) => element.id));
}

/** The markup of one case of the prerendered fixture, from the static response. */
async function staticCase(page: Page, mode: RenderMode, name: string): Promise<string> {
  const html = await (await page.request.get(fixtureUrl(mode, 'checkbox-group-prerender'))).text();
  const start = html.indexOf(`data-case="${name}"`);
  const next = html.indexOf('data-case="', start + 1);
  return html.slice(start, next < 0 ? undefined : next);
}

function staticIds(markup: string): string[] {
  return Array.from(markup.matchAll(/ id="([^"]+)"/g), (match) => match[1]!);
}

/** Submits the case's form (prevented) and returns the values FormData lists under `name`. */
async function submittedValues(container: Locator, name: string): Promise<string[]> {
  return container.evaluate(async (node, field) => {
    const form = node.querySelector('form')!;
    const submitted = new Promise<string[]>((resolve) => {
      form.addEventListener('submit', (event) => {
        event.preventDefault();
        resolve(new FormData(form).getAll(field).map(String));
      }, { once: true });
    });
    node.querySelector<HTMLElement>('[data-submit]')!.click();
    return submitted;
  }, name);
}

/** Opens the Form fixture and waits until every form and box has its behaviors attached. */
async function gotoForms(page: Page, mode: RenderMode, name: string): Promise<Locator> {
  const fixture = await gotoFixture(page, mode, 'checkbox-group-form');
  await expect(fixture).toHaveAttribute('data-attached', 'true');
  return fixture.locator(`[data-case="${name}"]`);
}

/** A barrier for the Form fixture: clicks its sync button and waits for C# to count it. */
async function settleForms(container: Locator): Promise<void> {
  const fixture = container.locator('xpath=ancestor::*[@data-fixture][1]');
  const before = Number(await fixture.getAttribute('data-sync'));
  await fixture.locator('[data-sync-button]').evaluate((element) => (element as HTMLElement).click());
  await expect(fixture).toHaveAttribute('data-sync', String(before + 1));
}

/** The boxes of a case, in document order. */
function boxes(container: Locator): Locator {
  return container.locator('[role="checkbox"]');
}

test.describe('<CheckboxGroup />', () => {
  test.describe('Form', () => {
    test('includes the checkbox group value in form submission', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="submit"]');
      expect(await submittedValues(container, 'apple')).toEqual(['fuji-apple', 'gala-apple']);
    });

    test('excludes parent checkboxes from form submission', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="submit-parent"]');
      await expect(box(container, 'parent')).toHaveAttribute('aria-checked', 'mixed');

      await box(container, 'button-3').click();
      await expect(box(container, 'parent')).toHaveAttribute('aria-checked', 'true');

      expect(await submittedValues(container, 'apple')).toEqual(['fuji-apple', 'gala-apple', 'granny-smith-apple']);
    });
  });

  test.describe('Field', () => {
    test('validationMode=onChange keeps the error until every required checkbox is ticked', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="required-change"]');
      const error = container.locator('[data-testid="error"]');
      await expect(error).toHaveCount(0);

      // Ticking the second (last-mounted) checkbox must not clear the requirement on the first.
      await box(container, 'cb-https').click();
      await expect(error).toHaveText('required');

      await box(container, 'cb-http').click();
      await expect(error).toHaveCount(0);
    });

    test('validationMode=onBlur keeps the error until every required checkbox is ticked', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="required-blur"]');

      const error = container.locator('[data-testid="error"]');

      await box(container, 'cb-https').click();
      await settle(fixture);
      await expect(error).toHaveCount(0);

      await box(container, 'cb-https').evaluate((element) => (element as HTMLElement).blur());
      await expect(error).toHaveText('required');

      await box(container, 'cb-http').click();
      await expect(error).toHaveCount(0);
    });

    // CKG-FRM-09, CHK-FRM-11 (ADR 05 Amendments 2026-12-03): Base UI validates the group's change in the click and commits
    // the group's value in the member's blur, so the commit's verdict stands. The port validates the group's change after
    // the render that shows it, a round trip after the click on Server, so a blur inside that round trip committed first and
    // the late change's revalidate pass cleared the commit's error.
    test('port: a member toggle and a blur right after it keep the blur commit\'s error', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="on-blur-change"]');
      await box(container, 'cb-http').focus();

      await container.evaluate((element) => {
        element.querySelector<HTMLElement>('[data-testid="cb-http"]')!.click();
        element.querySelector<HTMLElement>('[data-after]')!.focus();
      });

      await expect(box(container, 'cb-http')).toHaveAttribute('aria-checked', 'true');
      await expect(box(container, 'cb-http')).toHaveAttribute('aria-invalid', 'true');
      await expect(container.locator('[data-testid="error"]')).toHaveText('no http');
    });

    // CHK-FRM-11 (ADR 05 Amendments 2026-12-03, the review of the follow-up): a box in a field of its own inside a group
    // outside any field commits the group's value at its blur. A commit that waited for the group's value reaction never ran,
    // because a group without a field never reported that reaction as run, and the error never showed (red on Server before
    // the follow-up's redesign; green on the base on both modes, so coverage).
    test('port: a box in its own field inside a group outside any field commits at a blur right after its toggle', { tag: '@coverage' }, async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="box-field-in-group"]');
      await box(container, 'cb-a').focus();

      await container.evaluate((element) => {
        element.querySelector<HTMLElement>('[data-testid="cb-a"]')!.click();
        element.querySelector<HTMLElement>('[data-after]')!.focus();
      });

      await expect(box(container, 'cb-a')).toHaveAttribute('aria-checked', 'true');
      await expect(container.locator('[data-testid="error"]')).toHaveText('ticked');
    });

    test('clears custom validity from disabled registered inputs when the group becomes valid', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="custom-validity"]');
      const httpInput = container.locator('input[type="checkbox"][value="http"]');

      await box(container, 'cb-http').click();
      await expect.poll(() => httpInput.evaluate((input) => (input as HTMLInputElement).validity.customError)).toBe(true);

      await container.locator('[data-disable]').click();
      await expect(box(container, 'cb-http')).toHaveAttribute('data-disabled', '');
      await box(container, 'cb-https').click();

      await expect.poll(() => httpInput.evaluate((input) => (input as HTMLInputElement).validity.customError)).toBe(false);
    });

    test('port: [data-filled] reaches the group and its members after the interactive render', async ({ page, mode }) => {
      // CKG-STA-11 (checkbox-group §9: on Server the write lands one round trip after the render).
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="filled"]');
      await expect(container.locator('[data-group]')).toHaveAttribute('data-filled', '');
      await expect(box(container, 'apple')).toHaveAttribute('data-filled', '');
      await expect(box(container, 'apple')).toHaveAttribute('aria-checked', 'false');
    });

    test('port: a parent box controls the members that registered, and drops one that unmounts', async ({ page, mode }) => {
      // CKG-ARIA-06 (checkbox-group §9: on Server the registration lands one round trip after the render).
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="controls"]');
      const fuji = await box(container, 'fuji').getAttribute('id');
      const gala = await box(container, 'gala').getAttribute('id');
      await expect(box(container, 'parent')).toHaveAttribute('aria-controls', `${fuji} ${gala}`);

      await container.locator('[data-unmount]').click();

      await expect(box(container, 'parent')).toHaveAttribute('aria-controls', `${fuji}`);
    });
  });

  test.describe('Field.Label', () => {
    test('gives each checkbox in a shared Field.Root its own accessible name', async ({ page, mode }) => {
      const fixture = await gotoGroups(page, mode);
      const container = fixture.locator('[data-case="names"]');
      for (const [testId, name] of [['parent', 'All'], ['fuji', 'Fuji'], ['gala', 'Gala']] as const) {
        await expect(box(container, testId)).toHaveAttribute('aria-labelledby', /.+/);
        const labelId = await box(container, testId).getAttribute('aria-labelledby');
        await expect(page.locator(`[id="${labelId}"]`)).toHaveText(name);
        await expect(box(container, testId)).toHaveAccessibleName(name);
      }
    });

    for (const nativeButton of [false, true]) {
      test(`keeps checkbox ids unique in a shared Field.Root during SSR (nativeButton=${nativeButton})`, async ({ page, mode }) => {
        const ids = staticIds(await staticCase(page, mode, nativeButton ? 'shared-native' : 'shared'));
        expect(ids).toHaveLength(nativeButton ? 4 : 7);
        expect(new Set(ids).size).toBe(ids.length);

        // CKG-DOM-06 on the client.
        const fixture = await gotoFixture(page, mode, 'checkbox-group-prerender');
        const container = fixture.locator(`[data-case="${nativeButton ? 'shared-native' : 'shared'}"]`);
        await expect(container.locator('[data-label]')).not.toHaveAttribute('for');
        const clientIds = await idsIn(container);
        expect(clientIds).toHaveLength(nativeButton ? 4 : 7);
        expect(new Set(clientIds).size).toBe(clientIds.length);
      });
    }

    test('labels the group rather than pointing Field.Label at one checkbox inside it', async ({ page, mode }) => {
      // CKG-ARIA-03: the server markup still carries the label's `for` (checkbox-group §9).
      const markup = await staticCase(page, mode, 'shared');
      expect(markup.match(/<label[^>]*data-label[^>]*>/)?.[0]).toMatch(/ for="[^"]+"/);

      const fixture = await gotoFixture(page, mode, 'checkbox-group-prerender');
      const container = fixture.locator('[data-case="shared"]');
      const label = container.locator('[data-label]');
      await expect(label).not.toHaveAttribute('for');
      await expect(container.locator('[role="group"]')).toHaveAttribute('aria-labelledby', (await label.getAttribute('id'))!);
    });

    for (const nativeButton of [false, true]) {
      for (const parent of [false, true]) {
        test(`associates Field.Label with a grouped Checkbox during SSR (nativeButton=${nativeButton}, parent=${parent})`, async ({ page, mode }) => {
          const markup = await staticCase(page, mode, `associate-${nativeButton ? 'native' : 'input'}-${parent ? 'parent' : 'member'}`);
          const control = nativeButton
            ? markup.match(/<button[^>]*data-checkbox[^>]*>/)?.[0]
            : markup.match(/<input[^>]*type="checkbox"[^>]*>/)?.[0];
          const controlId = control?.match(/ id="([^"]+)"/)?.[1];
          expect(controlId).toBeTruthy();
          expect(markup.match(/<label[^>]*data-label[^>]*>/)?.[0].match(/ for="([^"]+)"/)?.[1]).toBe(controlId);
        });
      }
    }

    for (const nativeButton of [false, true]) {
      test(`assigns the label association once the fallback ids arrive (nativeButton=${nativeButton})`, async ({ page, mode }) => {
        // CheckboxRoot.react17.test.tsx, by its end state (checkbox §16 Q10: generated ids are drawn eagerly, so the
        // server markup already carries them): after hydration the item's label points at the box's labelable element.
        const fixture = await gotoFixture(page, mode, 'checkbox-group-prerender');
        const container = fixture.locator(`[data-case="associate-${nativeButton ? 'native' : 'input'}-member"]`);
        const labelable = nativeButton ? box(container, 'fuji') : container.locator('input[type="checkbox"]');
        await expect(labelable).toHaveAttribute('id', /.+/);
        await expect(container.locator('[data-label]')).toHaveAttribute('for', (await labelable.getAttribute('id'))!);
      });
    }

    for (const nativeButton of [false, true]) {
      test(`points parent aria-controls at the children once they register (nativeButton=${nativeButton})`, async ({ page, mode }) => {
        const name = nativeButton ? 'items-native' : 'items';
        const markup = await staticCase(page, mode, name);

        // Server markup claims nothing: the parent can't control a child that hasn't mounted.
        expect(markup.match(/<[a-z]+[^>]*data-testid="parent"[^>]*>/)?.[0]).not.toMatch(/aria-controls=/);
        const labels = Array.from(markup.matchAll(/<label[^>]*data-label[^>]*>/g), (match) => match[0].match(/ for="([^"]+)"/)?.[1]);
        for (const [index, testId] of ['parent', 'fuji'].entries()) {
          const root = markup.match(new RegExp(`<[a-z]+[^>]*data-testid="${testId}"[^>]*>[\\s\\S]*?<input[^>]*type="checkbox"[^>]*>`))?.[0] ?? '';
          const labelable = nativeButton ? root.match(/^<[^>]*>/)?.[0] : root.match(/<input[^>]*type="checkbox"[^>]*>$/)?.[0];
          const labelableId = labelable?.match(/ id="([^"]+)"/)?.[1];
          expect(labelableId).toBeTruthy();
          expect(labels[index]).toBe(labelableId);
        }

        const fixture = await gotoFixture(page, mode, 'checkbox-group-prerender');
        const container = fixture.locator(`[data-case="${name}"]`);
        const fuji = await box(container, 'fuji').getAttribute('id');
        await expect(box(container, 'parent')).toHaveAttribute('aria-controls', fuji!);
      });
    }
  });
  test.describe('Form (track 2)', () => {
    // The submission is the form module's: it reads every enrolled hidden input in the submit task, and the field
    // validates the group with that state (FFI-FRM-04). The values show as `name=a,b` pairs joined by `;`.
    test('prop: validationMode=onSubmit', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'on-submit');
      const [one, two, three] = [box(container, 'one'), box(container, 'two'), box(container, 'three')];
      for (const checkbox of [one, two, three]) {
        await expect(checkbox).not.toHaveAttribute('aria-invalid');
      }

      await two.click();
      for (const checkbox of [one, two, three]) {
        await expect(checkbox).not.toHaveAttribute('aria-invalid');
      }

      await container.locator('[data-submit]').click();
      for (const checkbox of [one, two, three]) {
        await expect(checkbox).toHaveAttribute('aria-invalid', 'true');
      }

      await one.click();
      await expect(container).toHaveAttribute('data-last-value', 'two,one');
      for (const checkbox of [one, two, three]) {
        await expect(checkbox).toHaveAttribute('aria-invalid', 'true');
      }

      await two.click();
      await three.click();
      await expect(container).toHaveAttribute('data-last-value', 'one,three');
      for (const checkbox of [one, two, three]) {
        await expect(checkbox).not.toHaveAttribute('aria-invalid');
      }
    });

    test('is validated as a group upon form submission', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'validated');

      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-calls', '1');
      await expect(container).toHaveAttribute('data-last-value', 'fuji-apple,gala-apple');
    });

    test('projects selected enabled checkboxes while preserving the logical validation value', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'projects');

      await container.locator('[data-submit]').click();
      await expect(container).toHaveAttribute('data-submits', '1');
      await expect(container).toHaveAttribute('data-last-value', 'apple,banana');
      await expect(container).toHaveAttribute('data-last-values', 'fruits=apple;other=value');
      await expect(container).toHaveAttribute('data-other-fruits', 'apple');
      await expect(container).toHaveAttribute('data-submitted', 'fruits=apple;other=value');

      await container.locator('[data-enable]').click();
      await expect(boxes(container).nth(1)).not.toHaveAttribute('data-disabled');
      await container.locator('[data-submit]').click();
      await expect(container).toHaveAttribute('data-submits', '2');
      await expect(container).toHaveAttribute('data-last-value', 'apple,banana');
      await expect(container).toHaveAttribute('data-last-values', 'fruits=apple,banana;other=value');
      await expect(container).toHaveAttribute('data-other-fruits', 'apple,banana');
      await expect(container).toHaveAttribute('data-submitted', 'fruits=apple,banana;other=value');
    });

    test('omits selected unmounted checkboxes while retaining group state across remounts', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'remount');

      await container.locator('[data-toggle]').click();
      await expect(box(container, 'banana')).toHaveCount(0);
      await container.locator('[data-submit]').click();
      await expect(container).toHaveAttribute('data-submitted', 'fruits=apple');

      await container.locator('[data-toggle]').click();
      await expect(box(container, 'banana')).toHaveAttribute('aria-checked', 'true');

      await container.locator('[data-submit]').click();
      await expect(container).toHaveAttribute('data-submits', '2');
      await expect(container).toHaveAttribute('data-submitted', 'fruits=apple,banana');
    });

    test('preserves the logical field-name value when Checkbox.Root has no value prop', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'field-name');

      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-submitted', 'fruits=fruits');
    });

    test('updates duplicate-value registrations before a parent layout effect submits', async ({ page, mode }) => {
      // checkbox-group §9's FRM-17 row: on Server the registrations are updated a round trip after the render, so the
      // submission follows the trimmed render rather than running inside it.
      const container = await gotoForms(page, mode, 'duplicates');

      await container.locator('[data-trim]').click();
      await expect(boxes(container)).toHaveCount(1);
      await container.locator('form').evaluate((form) => (form as HTMLFormElement).requestSubmit());

      await expect(container).toHaveAttribute('data-submitted', 'items=two');
    });

    test('unblocks submission after every checkbox in the group unmounts', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'unblocks');

      await container.locator('[data-submit]').click();
      await expect(boxes(container).first()).toHaveAttribute('aria-invalid', 'true');
      await expect(container).toHaveAttribute('data-submits', '0');

      await container.locator('[data-remove]').click();
      await expect(boxes(container)).toHaveCount(0);
      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-submits', '1');
    });

    test('still runs custom validation after every checkbox in the group unmounts', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'custom-after-unmount');

      await container.locator('[data-remove]').click();
      await expect(boxes(container)).toHaveCount(0);
      const calls = Number(await container.getAttribute('data-calls'));
      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-calls', String(calls + 1));
      await expect(container).toHaveAttribute('data-submits', '0');
    });

    for (const validationMode of ['onSubmit', 'onBlur'] as const) {
      test(`does not validate on change with validationMode=${validationMode} after the final checkbox unmounts`, async ({ page, mode }) => {
        const container = await gotoForms(page, mode, `final-unmount-${validationMode}`);

        await container.locator('[data-remove]').click();
        await expect(boxes(container)).toHaveCount(0);
        const calls = Number(await container.getAttribute('data-calls'));
        await container.locator('[data-select]').click();
        await settleForms(container);
        await expect(container).toHaveAttribute('data-calls', String(calls));

        await container.locator('[data-submit]').click();

        await expect(container).toHaveAttribute('data-calls', String(calls + 1));
        await expect(container).toHaveAttribute('data-last-value', 'one');
        await expect(container).toHaveAttribute('data-last-values', 'group=');
      });

      test(`respects validationMode=${validationMode} when a controlled group starts without inputs`, async ({ page, mode }) => {
        const container = await gotoForms(page, mode, `inputless-${validationMode}`);
        const calls = Number(await container.getAttribute('data-calls'));

        await container.locator('[data-select-one]').click();
        await settleForms(container);
        await expect(container).toHaveAttribute('data-calls', String(calls));

        await container.locator('[data-submit]').click();
        await expect(container).toHaveAttribute('data-calls', String(calls + 1));
        await expect(container).toHaveAttribute('data-last-value', 'one');
        await expect(container).toHaveAttribute('data-last-values', 'group=');

        await container.locator('[data-select-two]').click();
        await settleForms(container);
        await expect(container).toHaveAttribute('data-calls', String(calls + (validationMode === 'onSubmit' ? 2 : 1)));
      });
    }

    test('focuses a later invalid field when an inputless group is invalid without a control', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'focus-inputless');

      await container.locator('[data-submit]').click();

      await expect(container.locator('[data-testid="email"]')).toBeFocused();
    });

    test('focuses a later invalid field when every checkbox in an invalid group is disabled', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'focus-disabled');

      await container.locator('[data-submit]').click();

      await expect(container.locator('[data-testid="email"]')).toBeFocused();
    });

    test('omits selected checkboxes associated with another form', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'other-form');

      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-submitted', 'fruits=apple');
    });

    test('omits checkboxes disabled by a fieldset', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'fieldset');

      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-other-fruits', 'apple');
      await expect(container).toHaveAttribute('data-submitted', 'fruits=apple;other=value');
    });

    test('ignores required checkboxes associated with a different form', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'ignores-other-form');

      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-submits', '1');
    });

    test('stops validating a checkbox after it changes form owner', async ({ page, mode }) => {
      const container = await gotoForms(page, mode, 'changes-owner');

      await container.locator('[data-submit]').click();
      await expect(boxes(container).first()).toHaveAttribute('aria-invalid', 'true');
      await expect(container).toHaveAttribute('data-submits', '0');

      await container.locator('[data-move]').click();
      await expect(container.locator('input[type="checkbox"]')).toHaveAttribute('form', 'external-form');
      await container.locator('[data-submit]').click();

      await expect(container).toHaveAttribute('data-submits', '1');
    });
  });
  test.describe('Field.Error (track 1c)', () => {
    async function gotoErrors(page: Page, mode: RenderMode, name: string): Promise<Locator> {
      const fixture = await gotoFixture(page, mode, 'checkbox-group-errors');
      await expect(fixture).toHaveAttribute('data-attached', 'true');
      return fixture.locator(`[data-case="${name}"]`);
    }

    test('keeps a required error while another required checkbox in the group is unchecked', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'keeps-required');
      const checkboxes = container.locator('[data-testid="checkbox"]');
      const error = container.locator('[data-testid="error"]');

      await container.locator('[data-submit]').click();
      await expect(error).toHaveText('required');

      // Checking only one of the two required checkboxes must not clear the error.
      await checkboxes.nth(1).click();
      await container.locator('[data-submit]').click();
      await expect(error).toHaveText('required');

      await checkboxes.nth(0).click();
      await container.locator('[data-submit]').click();
      await expect(error).toHaveCount(0);
    });

    test('ignores a disabled required checkbox when validating the group', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'disabled-required');
      const error = container.locator('[data-testid="error"]');

      await container.locator('[data-submit]').click();
      await expect(error).toHaveText('required');

      await box(container, 'cb-enabled').click();
      await container.locator('[data-submit]').click();
      await expect(error).toHaveCount(0);
    });

    test('keeps validating the remaining required checkbox after a checked sibling unmounts', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'remaining-required');
      const error = container.locator('[data-testid="error"]');

      await container.locator('[data-submit]').click();
      await expect(error).toHaveText('required');

      await box(container, 'checkbox-https').click();
      await container.locator('[data-remove]').click();
      await expect(box(container, 'checkbox-https')).toHaveCount(0);
      await container.locator('[data-submit]').click();
      await expect(error).toHaveText('required');

      await box(container, 'checkbox-http').click();
      await container.locator('[data-submit]').click();
      await expect(error).toHaveCount(0);
    });

    test('focuses the first checkbox when the field receives an error from Form', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'first-on-error');
      const error = container.locator('[data-testid="error"]');
      await expect(error).toHaveCount(0);

      await container.locator('[data-submit]').click();

      const checkbox1 = boxes(container).first();
      await expect(checkbox1).toBeFocused();
      await expect(checkbox1).toHaveAttribute('aria-invalid', 'true');
      await expect(error).toHaveText('server error');
    });

    test('focuses the invalid checkbox when a later checkbox in the group fails validation', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'later-invalid');

      await container.locator('[data-submit]').click();

      await expect(container.locator('[data-testid="error"]')).toHaveText('required');
      await expect(container.locator('[data-testid="checkbox"]').nth(1)).toBeFocused();
    });

    test('skips a checkbox disabled by a fieldset when focusing Form errors', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'fieldset-skip');

      await container.locator('[data-submit]').click();

      await expect(box(container, 'enabled')).toBeFocused();
      await expect(box(container, 'disabled')).not.toBeFocused();
    });

    test('focuses a remaining checkbox when Form errors unmount the first checkbox', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'unmount-first');

      await container.locator('[data-submit]').click();

      await expect(box(container, 'first')).toHaveCount(0);
      await expect(box(container, 'second')).toBeFocused();
    });

    test('clears a custom error when an inputless group becomes valid after submission', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'inputless-clears');

      await container.locator('[data-submit]').click();
      await expect(container.getByText('required', { exact: true })).toBeVisible();

      await container.locator('[data-remove]').click();
      await expect(boxes(container)).toHaveCount(0);
      await container.locator('[data-select]').click();
      await expect(container.getByText('required', { exact: true })).toHaveCount(0);

      await container.locator('[data-submit]').click();
      await expect(container).toHaveAttribute('data-submits', '1');
    });

    test('skips a disabled representative checkbox on a later focus attempt', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'disabled-representative');

      await container.locator('[data-submit]').click();
      await expect(box(container, 'first')).toBeFocused();

      await container.locator('[data-disable-first]').click();
      await expect(box(container, 'first')).toHaveAttribute('data-disabled', '');
      await container.locator('[data-submit]').click();

      await expect(box(container, 'second')).toBeFocused();
    });

    test('focuses the first child checkbox instead of a parent checkbox for Form errors', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'parent-skip');

      await container.locator('[data-submit]').click();

      await expect(box(container, 'first')).toBeFocused();
      await expect(box(container, 'parent')).not.toBeFocused();
    });

    test('appends the id attribute of the error to aria-describedby of individual checkboxes', async ({ page, mode }) => {
      const container = await gotoErrors(page, mode, 'error-described');
      const error = container.locator('[data-testid="error"]');
      await expect(error).toHaveCount(1);

      const describedBy = await boxes(container).first().getAttribute('aria-describedby');
      expect(describedBy).toContain(await error.getAttribute('id'));
      expect(describedBy).toContain(await container.locator('[data-testid="description"]').getAttribute('id'));
    });

    test('sets grouped parent native input state when manually indeterminate', async ({ page, mode }) => {
      // CheckboxRoot.test.tsx (CHK-DOM-13): the parent's hidden input carries the indeterminate property.
      const container = await gotoErrors(page, mode, 'manual-indeterminate');

      await expect(container.locator('[data-testid="parent"] + input[type="checkbox"]')).toHaveJSProperty('indeterminate', true);
    });
  });
});

// The five portal titles left open to M4 on 2026-10-23 (CKG-STR-02, CKG-FRM-03, CKG-FRM-06, CKG-FOC-02; ADR 12 Amendments
// 2026-10-27 item 4), on the test-only FixturePortal of M4 track 1: each case's checkboxes are moved into a container
// outside its Form, as ReactDOM.createPortal renders them.
test.describe('<CheckboxGroup /> with portaled checkboxes', () => {
  async function gotoPortals(page: Page, mode: RenderMode, name: string): Promise<Locator> {
    const fixture = await gotoFixture(page, mode, 'checkbox-group-portal');
    await expect(fixture).toHaveAttribute('data-attached', 'true');
    return fixture.locator(`[data-case="${name}"]`);
  }

  test('includes a context-portaled checkbox without native form association', async ({ page, mode }) => {
    const container = await gotoPortals(page, mode, 'context');
    // The checkbox and its hidden input sit outside the form, in the portal's container.
    await expect(container.locator('#ckg-target-context [data-base-ui-portal] input')).toHaveCount(1);
    expect(await container.locator('#ckg-target-context input').evaluate((input) => (input as HTMLInputElement).form)).toBeNull();

    await container.locator('[data-submit]').click();

    // Field registration is context-driven, so a portaled checkbox with no explicit `form` association still projects
    // its value into `onFormSubmit`, like other field controls.
    await expect(container).toHaveAttribute('data-submits', '1');
    await expect(container).toHaveAttribute('data-submitted', 'fruits=apple');
  });

  test('includes a group fully portaled outside the form element', async ({ page, mode }) => {
    const container = await gotoPortals(page, mode, 'fully-portaled');
    await expect(container.locator('#ckg-target-full [data-checkbox]')).toHaveCount(2);

    await container.locator('[data-submit]').click();

    await expect(container).toHaveAttribute('data-submits', '1');
    await expect(container).toHaveAttribute('data-submitted', 'fruits=apple');
  });

  test('includes a portaled checkbox explicitly associated with the Form', async ({ page, mode }) => {
    const container = await gotoPortals(page, mode, 'explicit-form');
    expect(await container.locator('#ckg-target-explicit input').evaluate((input) => (input as HTMLInputElement).form?.id)).toBe('ckg-current-form');

    await container.locator('[data-submit]').click();

    await expect(container).toHaveAttribute('data-submits', '1');
    await expect(container).toHaveAttribute('data-submitted', 'fruits=apple');
  });

  test('validates and focuses required portaled checkboxes within the form', async ({ page, mode }) => {
    const container = await gotoPortals(page, mode, 'required');
    const portaled = container.getByTestId('portaled');

    await container.locator('[data-submit]').click();

    await expect(portaled).toBeFocused();
    await expect(container).toHaveAttribute('data-submits', '0');

    await portaled.click();
    await container.locator('[data-submit]').click();

    await expect(container).toHaveAttribute('data-submits', '1');
  });

  test('ignores a checkbox portaled into another form without a form attribute', async ({ page, mode }) => {
    const container = await gotoPortals(page, mode, 'external-form');
    expect(await container.locator('#ckg-external-form input').evaluate((input) => (input as HTMLInputElement).form?.id)).toBe('ckg-external-form');

    await container.locator('[data-submit]').click();

    await expect(container).toHaveAttribute('data-submits', '1');
  });
});
