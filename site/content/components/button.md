---
title: Button
subtitle: A button component that can be rendered as another tag or focusable when disabled.
description: An unstyled, accessible Blazor button component that can be rendered as another tag or focusable when disabled.
---

<demo name="button/hero"></demo>

## Usage guidelines

- **Submit buttons**: unlike the native button element, a `Button` renders `type="button"`. Give it `type="submit"` for it to submit its form.
- **Links**: `Button` enforces button semantics (`role="button"`, keyboard interaction, the disabled state). Do not use it for links. See [Rendering links as buttons](#rendering-links-as-buttons) below.

## Anatomy

Use the component as a single part:

```razor title="Anatomy"
<Button />
```

## Examples

### Rendering as another tag

The button stays keyboard accessible when it is rendered as another tag, such as a `<div>`: supply the element in `Render` and set `NativeButton="false"`.

```razor title="Custom tag button"
<Button NativeButton="false">
    <Render><div></div></Render>
    <ChildContent>Button that can contain complex children</ChildContent>
</Button>
```

### Rendering links as buttons

`Button` enforces button semantics. `NativeButton="false"` says that the rendered tag is not a `<button>`, but it must still be a tag that can take button semantics (`role="button"`, the keyboard handlers). Links (`<a>`) have semantics of their own and should not be rendered as buttons through `Render`.

If a link needs to look like a button, style the `<a>` element directly with CSS rather than use the `Button` component.

### Loading states

For a button that enters a loading state after activation, set `FocusableWhenDisabled="true"` so focus stays on the button while it is disabled. Because some combinations of browser and screen reader do not reliably announce a change to the text inside a focused button, use [`aria-labelledby`](https://www.w3.org/TR/accname-1.2/#computation-steps) to make the changing text the button's explicit accessible name.

<demo name="button/loading"></demo>

## API reference

<api part="Button"></api>
