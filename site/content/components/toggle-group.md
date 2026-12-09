---
title: Toggle Group
subtitle: Provides a shared state to a series of toggle buttons.
description: An unstyled, accessible Blazor toggle group component that provides shared state to a series of toggle buttons.
---

<demo name="toggle-group/hero"></demo>

## Anatomy

Wrap the [toggles](/components/toggle) that share the state:

```razor title="Anatomy"
<ToggleGroup>
    <Toggle />
</ToggleGroup>
```

The group's value is the list of the pressed toggles' `Value`s, an `IReadOnlyList<string>`. Set `DefaultValue` and leave the group to keep its own state, or bind it with `@bind-Value`:

```razor title="Controlled toggle group"
<ToggleGroup @bind-Value="alignment" aria-label="Text alignment">
    <Toggle Value="left" aria-label="Align left">…</Toggle>
    <Toggle Value="center" aria-label="Align center">…</Toggle>
</ToggleGroup>

@code {
    private IReadOnlyList<string> alignment = ["left"];
}
```

## Examples

### Multiple

Set `Multiple="true"` to allow pressing more than one toggle at a time.

<demo name="toggle-group/multiple"></demo>

## API reference

<api part="ToggleGroup"></api>
