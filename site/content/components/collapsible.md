---
title: Collapsible
subtitle: A collapsible panel controlled by a button.
description: An unstyled, accessible Blazor collapsible component that displays a panel controlled by a button.
---

<demo name="collapsible/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<CollapsibleRoot>
    <CollapsibleTrigger />
    <CollapsiblePanel />
</CollapsibleRoot>
```

## Examples

### Hidden until found

`HiddenUntilFound` hides the closed panel with [`hidden="until-found"`](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Global_attributes/hidden) so the browser can search its contents with find-in-page, <kbd>Ctrl</kbd>+<kbd>F</kbd> (<kbd>Cmd</kbd>+<kbd>F</kbd> on macOS), and reveal the panel when a match is found. The closed panel always remains in the document, which also makes its contents indexable by search engines.

Older browsers that don't support `hidden="until-found"` keep the panel hidden until its trigger opens it, and find-in-page skips over the contents.

```razor title="Searchable hidden panel"
<CollapsibleRoot>
    <CollapsibleTrigger>Shipping details</CollapsibleTrigger>
    <CollapsiblePanel HiddenUntilFound="true">Standard shipping takes 3–5 business days.</CollapsiblePanel>
</CollapsibleRoot>
```

See the [Accordion example](/components/accordion#hidden-until-found) for an interactive demo.

## API reference

### Root

<api part="CollapsibleRoot"></api>

### Trigger

<api part="CollapsibleTrigger"></api>

### Panel

<api part="CollapsiblePanel"></api>
