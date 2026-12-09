---
title: Checkbox
subtitle: An easily stylable checkbox component.
description: An unstyled, accessible Blazor checkbox component that is easy to customize.
---

<demo name="checkbox/hero"></demo>

## Usage guidelines

- **Form controls must have an accessible name**: give it one with a `<label>` element or the `Field` component. See [Labeling a checkbox](#labeling-a-checkbox).

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<CheckboxRoot>
    <CheckboxIndicator />
</CheckboxRoot>
```

## Examples

### Labeling a checkbox

An enclosing `<label>` is the simplest labeling pattern:

```razor title="Wrapping a label around a checkbox"
<label>
    <CheckboxRoot />
    Accept terms and conditions
</label>
```

### Rendering as a native button

By default, `CheckboxRoot` renders a `<span>` element, so that an enclosing label works. Render the checkbox as a native button when you use a sibling label (`for` and `id`):

```razor title="Sibling label pattern with a native button"
<div>
    <label for="notifications-checkbox">Enable notifications</label>
    <CheckboxRoot id="notifications-checkbox" NativeButton="true">
        <Render><button></button></Render>
        <ChildContent><CheckboxIndicator /></ChildContent>
    </CheckboxRoot>
</div>
```

A native button inside a wrapping label also works with `RenderFunction`, which places the hidden input outside the label and so keeps the HTML valid:

```razor title="Render function"
<CheckboxRoot NativeButton="true">
    <RenderFunction Context="props">
        <label>
            <button @attributes="props.Attributes"></button>
            Enable notifications
        </label>
    </RenderFunction>
</CheckboxRoot>
```

### Form integration

Use [Field](/components/field) to handle the label and the form integration:

```razor title="Using a checkbox in a form"
<Form>
    <FieldRoot Name="stayLoggedIn">
        <FieldLabel>
            <CheckboxRoot />
            Stay logged in for 7 days
        </FieldLabel>
    </FieldRoot>
</Form>
```

Inside an `EditForm`, `@bind-Checked` also connects the checkbox to Blazor's `EditContext`, so `DataAnnotationsValidator` and `ValidationMessage` work with it.

## API reference

### Root

<api part="CheckboxRoot"></api>

### Indicator

<api part="CheckboxIndicator"></api>
