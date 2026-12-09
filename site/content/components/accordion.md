---
title: Accordion
subtitle: A set of collapsible panels with headings.
description: An unstyled, accessible Blazor accordion component that displays a set of collapsible panels with headings.
---

<demo name="accordion/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<AccordionRoot TValue="string">
    <AccordionItem>
        <AccordionHeader>
            <AccordionTrigger />
        </AccordionHeader>
        <AccordionPanel />
    </AccordionItem>
</AccordionRoot>
```

`TValue` is the type of the items' values, which make up the accordion's value: the list of the open items. An item without a `Value` is identified by a generated id, which needs a `TValue` of `string`. Give each item a `Value` to open it initially with `DefaultValue`, or to own the open items with `@bind-Value`:

```razor title="Controlled accordion"
<AccordionRoot @bind-Value="openItems">
    <AccordionItem Value="@("shipping")">...</AccordionItem>
    <AccordionItem Value="@("returns")">...</AccordionItem>
</AccordionRoot>

@code {
    private IReadOnlyList<string> openItems = ["shipping"];
}
```

## Examples

### Open multiple panels

You can set up the accordion to allow multiple panels to be open at the same time with the `Multiple` parameter.

<demo name="accordion/multiple"></demo>

### Hidden until found

`HiddenUntilFound` hides closed panels with [`hidden="until-found"`](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Global_attributes/hidden) so the browser can search their contents and reveal the matching panel automatically. It can be set on each `AccordionPanel`, or once on `AccordionRoot` to apply to all panels.

To try it, press <kbd>Ctrl</kbd>+<kbd>F</kbd> (<kbd>Cmd</kbd>+<kbd>F</kbd> on macOS) and search for "restocking": the browser opens the closed panel containing the match. When `HiddenUntilFound` is enabled, closed panels always remain in the document, which also makes their contents indexable by search engines.

Older browsers that don't support `hidden="until-found"` keep panels hidden until their trigger opens them, and find-in-page skips over the contents.

<demo name="accordion/hidden-until-found"></demo>

## API reference

### Root

<api part="AccordionRoot"></api>

### Item

<api part="AccordionItem"></api>

### Header

<api part="AccordionHeader"></api>

### Trigger

<api part="AccordionTrigger"></api>

### Panel

<api part="AccordionPanel"></api>
