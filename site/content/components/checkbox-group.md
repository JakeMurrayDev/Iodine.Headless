---
title: Checkbox Group
subtitle: Provides shared state to a series of checkboxes.
description: An unstyled, accessible Blazor checkbox group component that provides a shared state for a series of checkboxes.
---

<demo name="checkbox-group/hero"></demo>

## Usage guidelines

- **Form controls must have an accessible name**: give it one with `<label>` elements, or the `Field` and `Fieldset` components. See [Labeling a checkbox group](#labeling-a-checkbox-group).

## Anatomy

Checkbox Group is composed with [Checkbox](/components/checkbox). Place them together:

```razor title="Anatomy"
<CheckboxGroup>
    <CheckboxRoot />
</CheckboxGroup>
```

## Examples

### Labeling a checkbox group

Label the group with `aria-labelledby` and a sibling label element:

```razor title="Using aria-labelledby to label a checkbox group"
<div id="protocols-label">Allowed network protocols</div>
<CheckboxGroup aria-labelledby="protocols-label">...</CheckboxGroup>
```

An enclosing `<label>` is the simplest labeling pattern for each checkbox:

```razor title="Using an enclosing label to label a checkbox"
<label>
    <CheckboxRoot Value="http" />
    HTTP
</label>
```

### Rendering as a native button

By default, `CheckboxRoot` renders a `<span>` element, so that an enclosing label works. Render each checkbox as a native button when you use sibling labels (`for` and `id`):

```razor title="Sibling label pattern with a native button"
<div id="protocols-label">Allowed network protocols</div>
<CheckboxGroup aria-labelledby="protocols-label">
    <div>
        <label for="protocol-http">HTTP</label>
        <CheckboxRoot id="protocol-http" Value="http" NativeButton="true">
            <Render><button></button></Render>
            <ChildContent><CheckboxIndicator /></ChildContent>
        </CheckboxRoot>
    </div>
</CheckboxGroup>
```

A native button inside a wrapping label also works with `RenderFunction`, which places the hidden input outside the label and so keeps the HTML valid:

```razor title="Render function"
<div id="protocols-label">Allowed network protocols</div>
<CheckboxGroup aria-labelledby="protocols-label">
    <CheckboxRoot Value="http" NativeButton="true">
        <RenderFunction Context="props">
            <label>
                <button @attributes="props.Attributes"></button>
                HTTP
            </label>
        </RenderFunction>
    </CheckboxRoot>
</CheckboxGroup>
```

### Form integration

Use [Field](/components/field) and [Fieldset](/components/fieldset) to label the group and integrate it with a form. The fieldset renders as the group through `RenderFunction`, so its legend labels the group:

```razor title="Using a checkbox group in a form"
<Form>
    <FieldRoot Name="allowedNetworkProtocols">
        <FieldsetRoot>
            <RenderFunction Context="fieldset">
                <CheckboxGroup @attributes="fieldset.Attributes">@fieldset.ChildContent</CheckboxGroup>
            </RenderFunction>
            <ChildContent>
                <FieldsetLegend>Allowed network protocols</FieldsetLegend>
                <FieldItem>
                    <FieldLabel>
                        <CheckboxRoot Value="http" />
                        HTTP
                    </FieldLabel>
                </FieldItem>
                <FieldItem>
                    <FieldLabel>
                        <CheckboxRoot Value="https" />
                        HTTPS
                    </FieldLabel>
                </FieldItem>
                <FieldItem>
                    <FieldLabel>
                        <CheckboxRoot Value="ssh" />
                        SSH
                    </FieldLabel>
                </FieldItem>
            </ChildContent>
        </FieldsetRoot>
    </FieldRoot>
</Form>
```

Inside an `EditForm`, `@bind-Value` on the group also connects it to Blazor's `EditContext`, so `DataAnnotationsValidator` and `ValidationMessage` work with it.

### Parent checkbox

A checkbox that controls the other checkboxes of a `CheckboxGroup`:

1. Make the `CheckboxGroup` controlled, with `@bind-Value`
2. Pass the values of all the child checkboxes to the group's `AllValues` parameter
3. Set `Parent="true"` on the parent `CheckboxRoot`

The group sets the parent checkbox's indeterminate state (`data-indeterminate`, `aria-checked="mixed"`) when some, but not all, of the child checkboxes are ticked.

<demo name="checkbox-group/parent"></demo>

```razor title="A parent checkbox"
<CheckboxGroup @bind-Value="value" AllValues="apples">
    <label>
        <CheckboxRoot Parent="true" />
        Apples
    </label>
    <label>
        <CheckboxRoot Value="fuji-apple" />
        Fuji
    </label>
    ...
</CheckboxGroup>

@code {
    private static readonly IReadOnlyList<string> apples = ["fuji-apple", "gala-apple", "granny-smith-apple"];

    private IReadOnlyList<string> value = [];
}
```

### Nested parent checkbox

Groups nest: a parent checkbox in an inner group can count as one value of the outer group. Keep the two values in step in the groups' `ValueChanged` handlers, and set `Indeterminate` on the outer parent while the inner group is partly ticked.

<demo name="checkbox-group/nested"></demo>

## API reference

<api part="CheckboxGroup"></api>
