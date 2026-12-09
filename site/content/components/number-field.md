---
title: Number Field
subtitle: A numeric input element with increment and decrement buttons, and a scrub area.
description: An unstyled, accessible Blazor number field component with increment and decrement buttons, and a scrub area.
---

<demo name="number-field/hero"></demo>

## Usage guidelines

- **Form controls must have an accessible name**: give it one with a `<label>` element or the [Field](/components/field) component. `Id` on `NumberFieldRoot` sets the id of the visible input, so a `<label for="…">` can point at it, as in the example above.

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<NumberFieldRoot>
    <NumberFieldScrubArea>
        <NumberFieldScrubAreaCursor />
    </NumberFieldScrubArea>
    <NumberFieldGroup>
        <NumberFieldDecrement />
        <NumberFieldInput />
        <NumberFieldIncrement />
    </NumberFieldGroup>
</NumberFieldRoot>
```

## API reference

### Root

<api part="NumberFieldRoot"></api>

### ScrubArea

<api part="NumberFieldScrubArea"></api>

### ScrubAreaCursor

<api part="NumberFieldScrubAreaCursor"></api>

### Group

<api part="NumberFieldGroup"></api>

### Decrement

<api part="NumberFieldDecrement"></api>

### Input

<api part="NumberFieldInput"></api>

### Increment

<api part="NumberFieldIncrement"></api>
