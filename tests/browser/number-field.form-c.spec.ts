import { type Locator } from '@playwright/test';
import { test, expect, delayCircuit, type Page, type RenderMode } from './helpers';
import { Fixture } from './helpers/navigation';

// Batch C of 6b's L4 titles (issue 277; NUM-API-06, NUM-API-15, NUM-API-17, NUM-FRM-02, NUM-FRM-03, NUM-FRM-08,
// NUM-FRM-12, NUM-DOM-01, NUM-DOM-05, NUM-DOM-11): NumberFieldRoot.test.tsx's titles whose assertion is native (constraint
// validation of the hidden input, a native form submission, the `form` attribute) on the `number-field-input` fixture's `c-`
// cases and the `number-field-form` fixture's `c-` cases, Server then WebAssembly. Base UI's fireEvent.change is Playwright's
// fill (the value set, then an input event, no keydown), its fireEvent.blur the locator's blur, its click a real click. A
// submission is witnessed by a capture listener on the form that reads its FormData at the submit event.

async function gotoInput(page: Page, mode: RenderMode, inputCase: string) {
  await page.goto(`/${mode}/number-field-input?case=${inputCase}`, { waitUntil: 'commit' });
  await page.locator(Fixture.started).waitFor({ state: 'attached' });
  const fixture = page.locator(Fixture.interactive('number-field-input'));
  // The circuit may take longer than the expect timeout to become interactive under load (PR 308's run 44452252075).
  await fixture.waitFor({ state: 'attached' });
  await expect(fixture).toHaveAttribute('data-attached', 'true');
  const input = fixture.getByRole('textbox');
  return { fixture, input, hidden: fixture.locator('input[type="number"][name="quantity"]') };
}

async function gotoForm(page: Page, mode: RenderMode, formCase: string): Promise<Locator> {
  await page.goto(`/${mode}/number-field-form?case=${formCase}`, { waitUntil: 'commit' });
  await page.locator(Fixture.started).waitFor({ state: 'attached' });
  const fixture = page.locator(Fixture.interactive('number-field-form'));
  // The circuit may take longer than the expect timeout to become interactive under load (PR 308's run 44452252075).
  await fixture.waitFor({ state: 'attached' });
  await expect(fixture).toHaveAttribute('data-attached', 'true');
  return fixture;
}

/** Appends `[value]` of the form's `name` entry to the form's data-submits at each submit event that fires. */
async function recordSubmits(form: Locator, name: string): Promise<void> {
  await form.evaluate((element, entry) => {
    element.addEventListener(
      'submit',
      () => {
        const value = String(new FormData(element as HTMLFormElement).get(entry));
        element.setAttribute('data-submits', `${element.getAttribute('data-submits') ?? ''}[${value}]`);
      },
      { capture: true },
    );
  }, name);
}

async function validity(hidden: Locator) {
  return hidden.evaluate((element: HTMLInputElement) => ({
    stepMismatch: element.validity.stepMismatch,
    formValid: element.form!.checkValidity(),
  }));
}

test('blocks submission when step mismatch occurs with default step', async ({ page, mode }) => {
  const { fixture, input, hidden } = await gotoInput(page, mode, 'c-step-default');

  await input.fill('0.11');
  await expect(fixture).toHaveAttribute('data-changes', '0.11/input-change');

  await expect(hidden).toHaveValue('0.11');
  expect(await validity(hidden)).toMatchObject({ stepMismatch: true, formValid: false });
});

// Base UI runs this title under jsdom only, because Chromium's validation bubble blocked its browser run; Playwright's click
// is not blocked by the bubble, so the port runs it here once, in the browser, on both render modes. The second submission's
// entry alone in data-submits proves the first click submitted nothing.
test('prevents form submission when the value does not match the step', async ({ page, mode }) => {
  const { fixture, input, hidden } = await gotoInput(page, mode, 'c-step-submit');
  const form = fixture.getByTestId('form');
  await recordSubmits(form, 'quantity');

  await input.focus();

  await input.fill('0.11');
  await expect(hidden).toHaveValue('0.11');
  await fixture.getByText('submit').click();

  await input.fill('0.1');
  await expect(hidden).toHaveValue('0.1');
  await fixture.getByText('submit').click();

  await expect(form).toHaveAttribute('data-submits', '[0.1]');
});

test.describe('Form', () => {
  // Design point 12 (a), chosen by the user 2026-11-19: the hidden input of a root with no `min` measured its step grid from
  // 0, since Blazor sets only the `value` property; React syncs the `value` content attribute (react issue 12334,
  // NumberFieldRoot.tsx:530-532), which anchors the grid at the value. The `number-field` module now keeps the attribute
  // equal to the value, so 54.5 with the default step of 1 submits (NUM-API-17, NUM-FRM-02, NUM-DOM-06).
  test('submits to an external form when `form` is provided', async ({ page, mode }) => {
    const fixture = await gotoForm(page, mode, 'c-external');
    const form = fixture.locator('#external-form');
    await recordSubmits(form, 'test');

    await fixture.getByText('Submit').click();

    await expect(form).toHaveAttribute('data-submits', '[54.5]');
  });

  test('triggers native HTML validation on submit', async ({ page, mode }) => {
    const fixture = await gotoForm(page, mode, 'c-required');
    const submit = fixture.getByText('Submit');

    await expect(fixture.getByTestId('error')).toHaveCount(0);

    await submit.click();

    await expect(fixture.getByTestId('error')).toHaveText(['required']);
  });
});

// FFI-FRM-04, FFI-EVT-01 (the field and form audit's F4, 2026-12-01): Base UI validates a submission against a DOM that
// already shows the cleared value. On Server the clear's render and the hidden input's update reach the page after the Enter's
// submission read the old "5", so the form must bring C#-written controls up to date before it validates.
// Server-only bug: on WebAssembly the clear's render and the hidden input's update land inside the input event.
test('port: a required number field cleared just before Enter blocks the submission', { tag: '@coverage-wasm' }, async ({ page, mode }) => {
  await delayCircuit(page, 75);
  const fixture = await gotoForm(page, mode, 'c-required-enter');
  const input = fixture.getByTestId('input');
  await expect(input).toHaveValue('5');

  await input.fill('');
  await input.press('Enter');

  await expect(input).toHaveAttribute('aria-invalid', 'true');
  await expect(fixture).toHaveAttribute('data-form-submits', '');
});

test.describe('prop: validationMode', () => {
  // Each step waits for the hidden input to carry the typed value (C#'s answer, a leg after Base UI's synchronous change)
  // before it reads the field's state; an error is matched as the only element with the test id, so an exiting error counts.
  test('onSubmit', async ({ page, mode }) => {
    const fixture = await gotoForm(page, mode, 'c-on-submit');
    const input = fixture.getByTestId('input');
    const root = fixture.getByTestId('root');
    const hidden = fixture.locator('input[type=number]');
    const error = fixture.getByTestId('error');
    await expect(input).not.toHaveAttribute('aria-invalid');

    await input.fill('1');
    await input.blur();
    await expect(hidden).toHaveValue('1');
    await expect(input).not.toHaveAttribute('aria-invalid');
    await expect(error).toHaveCount(0);

    await input.fill('');
    await input.blur();
    await expect(hidden).toHaveValue('');
    await expect(input).not.toHaveAttribute('aria-invalid');
    await expect(error).toHaveCount(0);

    await fixture.getByText('submit').click();
    await expect(input).toHaveAttribute('aria-invalid', 'true');
    await expect(error).toHaveText(['valueMissing error']);
    await expect(root).toHaveAttribute('data-invalid');
    await expect(input).toHaveAttribute('data-invalid');

    await input.fill('2');
    await expect(hidden).toHaveValue('2');
    await expect(input).not.toHaveAttribute('aria-invalid');
    await expect(error).toHaveCount(0);
    await expect(root).not.toHaveAttribute('data-invalid');
    await expect(input).not.toHaveAttribute('data-invalid');
    await expect(root).toHaveAttribute('data-valid');
    await expect(input).toHaveAttribute('data-valid');
    // re-invalidate the field value
    await input.fill('1');
    await expect(input).toHaveAttribute('aria-invalid', 'true');
    await expect(error).toHaveText(['custom error']);

    await input.fill('3');
    await expect(hidden).toHaveValue('3');
    await expect(input).not.toHaveAttribute('aria-invalid');
    await expect(error).toHaveCount(0);

    await input.fill('');
    await expect(input).toHaveAttribute('aria-invalid', 'true');
    await expect(error).toHaveText(['valueMissing error']);
  });
});

// NUM-FRM-05, NUM-FRM-08 (the field and form audit's F11, 2026-12-01): the autofill's own validation and each value's change
// validation wait for the hidden input's next report (DP6). The requests that report answered together resumed in the
// runtime's order: newest first on WebAssembly, so the autofill's validation ran last and the field showed the autofilled
// number's error beside the typed number. WebAssembly-only bug: the circuit's dispatcher ran them in order on Server.
test('port: an autofill and a keystroke right after it leave the verdict of the typed value', { tag: '@coverage-server' }, async ({ page, mode }) => {
  const fixture = await gotoForm(page, mode, 'c-autofill-typed');
  const input = fixture.getByTestId('input');
  const hidden = fixture.locator('input[type=number]');
  const error = fixture.getByTestId('error');
  await input.focus();

  // The browser's autofill writes 7 into the hidden input; the user's keystroke follows in the same task.
  await fixture.evaluate((element) => {
    const autofilled = element.querySelector<HTMLInputElement>('input[type=number]')!;
    const typed = element.querySelector<HTMLInputElement>('[data-testid=input]')!;
    autofilled.value = '7';
    autofilled.dispatchEvent(new Event('change', { bubbles: true }));
    typed.value = '8';
    typed.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: '8' }));
  });

  await expect(hidden).toHaveValue('8');
  await expect(input).toHaveValue('8');
  await expect(input).not.toHaveAttribute('aria-invalid');
  await expect(error).toHaveCount(0);
});

// NUM-FRM-08, NUM-FRM-09 (ADR 05 Amendments 2026-12-03, the review of the follow-up): Base UI validates 5 in its input
// event, commits 5 at the blur (the error), then the next keystroke's change to 56 revalidates and clears it. A commit that
// waited for a value reaction the after-render ran for a later value would keep the error; the root handles the input's
// reports in order, so the refocus and the second keystroke wait for the blur. Coverage (green on the base on both modes).
test('port: a keystroke, a blur, a refocus and another keystroke inside one round trip end on the last value\'s revalidation', { tag: '@coverage' }, async ({ page, mode }) => {
  await delayCircuit(page, 75);
  const fixture = await gotoForm(page, mode, 'c-blur-typed');
  const input = fixture.getByTestId('input');
  const hidden = fixture.locator('input[type=number]');
  await input.focus();

  await fixture.evaluate((element) => {
    const typed = element.querySelector<HTMLInputElement>('[data-testid=input]')!;
    const outside = element.querySelector<HTMLElement>('[data-testid=outside]')!;
    typed.value = '5';
    typed.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: '5' }));
    outside.focus();
    typed.focus();
    typed.value = '56';
    typed.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: '6' }));
  });

  await expect(hidden).toHaveValue('56');
  await expect(input).not.toHaveAttribute('aria-invalid');
  await expect(fixture.getByTestId('error')).toHaveCount(0);
});

// NUM-FRM-08, NUM-FRM-09 (ADR 05 Amendments 2026-12-03): Base UI validates the typed value's change in the input event and
// commits in the blur, so the commit's verdict stands. The port validates the change after the render that shows it, a
// round trip after the keystroke on Server, so a blur inside that round trip committed first and the late change's
// revalidate pass cleared the commit's error.
test('port: a keystroke and a blur right after it keep the blur commit\'s error', async ({ page, mode }) => {
  const fixture = await gotoForm(page, mode, 'c-blur-typed');
  const input = fixture.getByTestId('input');
  const hidden = fixture.locator('input[type=number]');
  await input.focus();

  await fixture.evaluate((element) => {
    const typed = element.querySelector<HTMLInputElement>('[data-testid=input]')!;
    typed.value = '5';
    typed.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: '5' }));
    element.querySelector<HTMLElement>('[data-testid=outside]')!.focus();
  });

  await expect(hidden).toHaveValue('5');
  await expect(input).toHaveAttribute('aria-invalid', 'true');
  await expect(fixture.getByTestId('error')).toHaveText('too small');
});
