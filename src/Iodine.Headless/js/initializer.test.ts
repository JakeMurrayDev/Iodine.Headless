// L3 (ADR 06 §1): the library's JS initializer in jsdom. The form guard of the field and form audit's F6 (FRM-EVT-01,
// FRM-DOM-01): a Form's native submission is prevented until the form module attaches to it.
import { afterEach, describe, expect, it } from 'vitest';
import { attach } from './form';
import { guardFormSubmissions } from './initializer';
import type { DotNetTwin, TwinHandle } from './twin';

const handles: TwinHandle[] = [];

afterEach(() => {
  for (const handle of handles.splice(0)) {
    handle.dispose();
  }
  document.body.innerHTML = '';
});

/** Submits the form and returns whether the submission reached the end of its dispatch with its default prevented. */
function submit(form: HTMLFormElement): boolean {
  let prevented = false;
  const record = (event: Event) => {
    prevented = event.defaultPrevented;
    event.preventDefault();
  };
  window.addEventListener('submit', record);
  form.requestSubmit();
  window.removeEventListener('submit', record);
  return prevented;
}

describe('form guard', () => {
  it('prevents the native submission of a Form the form module has not attached, and of no other form', () => {
    guardFormSubmissions();
    guardFormSubmissions();
    document.body.innerHTML = '<form id="iodine" data-iodine-form novalidate></form><form id="plain"></form>';

    expect(submit(document.querySelector<HTMLFormElement>('#iodine')!)).toBe(true);
    expect(submit(document.querySelector<HTMLFormElement>('#plain')!)).toBe(false);
  });

  it('lets the form module handle a Form once it attaches, and guards it again after the handle is disposed', () => {
    guardFormSubmissions();
    document.body.innerHTML = '<form id="iodine" data-iodine-form novalidate></form>';
    const form = document.querySelector<HTMLFormElement>('#iodine')!;
    const twin: DotNetTwin = {
      invokeMethod<T>(): T {
        throw new Error('The current dispatcher does not support synchronous calls from JS to .NET.');
      },
      invokeMethodAsync<T>(): Promise<T> {
        return Promise.resolve(JSON.stringify({ verdict: 'handled' }) as T);
      },
    };
    const handle = attach(form, JSON.stringify({ submit: { token: 'guard-token' } }), twin);
    handles.push(handle);
    const reported: Event[] = [];
    form.addEventListener('submit', (event) => reported.push(event));

    form.requestSubmit();
    handle.dispose();
    handles.splice(0);

    expect(reported).toHaveLength(1);
    expect(submit(form)).toBe(true);
  });
});
