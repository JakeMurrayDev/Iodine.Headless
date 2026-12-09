---
title: Input
subtitle: A native input element that automatically works with Field.
description: An unstyled, accessible Blazor input component.
---

<demo name="input/hero"></demo>

## Usage guidelines

- **Form controls must have an accessible name**: give it one with a `<label>` element or the [Field](/components/field) component.

## Anatomy

Use the component as a single part:

```razor title="Anatomy"
<Input />
```

Bind the value with `@bind-Value`, or set `DefaultValue` and leave the input to keep its own value. Native attributes such as `type`, `placeholder`, `required` and `pattern` pass through to the `<input>` element; inside a [Field](/components/field) they drive its validation.

```razor title="Controlled input"
<Input @bind-Value="name" placeholder="Your name" />

@code {
    private string? name;
}
```

## API reference

<api part="Input"></api>
