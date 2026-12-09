---
title: Slider
subtitle: An easily stylable range input.
description: An unstyled, accessible Blazor slider component that works like a range input and is easy to style.
---

<demo name="slider/hero"></demo>

## Usage guidelines

- **Form controls must have an accessible name**: prefer `SliderLabel`, or give each `SliderThumb` an `aria-label` when no visible label is rendered. See [Labeling a slider](#labeling-a-slider).

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<SliderRoot>
    <SliderLabel />
    <SliderValue />
    <SliderControl>
        <SliderTrack>
            <SliderIndicator />
            <SliderThumb />
        </SliderTrack>
    </SliderControl>
</SliderRoot>
```

## Examples

### Labeling a slider

A single-thumb slider without a visible label (such as a volume control) can be labeled with `aria-label` on `SliderThumb`. The thumb passes it to its hidden range input, the element that takes focus:

```razor title="Slider with invisible label"
<SliderRoot>
    <SliderControl>
        <SliderTrack>
            <SliderIndicator />
            <SliderThumb aria-label="Volume" />
        </SliderTrack>
    </SliderControl>
</SliderRoot>
```

A visible label can be created with `SliderLabel`:

```razor title="Slider with visible label"
<SliderRoot>
    <SliderLabel>Volume</SliderLabel>
    <SliderControl>
        <SliderTrack>
            <SliderIndicator />
            <SliderThumb />
        </SliderTrack>
    </SliderControl>
</SliderRoot>
```

For a multi-thumb range slider with a visible label, add `aria-label` on each `SliderThumb` to tell them apart:

```razor title="Labeling multi-thumb range sliders"
<SliderRoot DefaultValues="@(new double[] { 25, 75 })">
    <SliderLabel>Price range</SliderLabel>
    <SliderControl>
        <SliderTrack>
            <SliderIndicator />
            <SliderThumb Index="0" aria-label="Minimum price" />
            <SliderThumb Index="1" aria-label="Maximum price" />
        </SliderTrack>
    </SliderControl>
</SliderRoot>
```

`GetAriaLabel` and `GetAriaValueText` on `SliderThumb` compute the label and the announced text from the thumb's index and value, and win over the attributes.

### Range slider

A slider takes one number or a list of numbers, as two separate sets of parameters:

- `Value`, `DefaultValue` and `OnValueChange`, typed `double?`, make a single-thumb slider.
- `Values`, `DefaultValues` and `OnValuesChange`, typed `IReadOnlyList<double>`, make a range slider. Place one `SliderThumb` for each value in the list.

Give each thumb of a range slider its `Index`, the position of its value in the list, so that the prerendered markup places it before the slider is interactive.

`ThumbCollisionBehavior` on `SliderRoot` sets what a dragged thumb does when it reaches a neighbour: `Push` (the default) moves the neighbour along, `Swap` lets the thumbs pass each other, and `None` stops at the neighbour.

<demo name="slider/range-slider"></demo>

### Steps

Use `Step` to snap the value to multiples of a given increment, and `LargeStep` to set the increment of Page Up and Page Down, and of Shift with an arrow key.

<demo name="slider/steps"></demo>

`SliderValue` shows the value formatted with the root's `Format`, a .NET numeric format string such as `C2` or `P0`, under its `Culture`. To render something else, give it a `ValueContent` template, which receives the formatted values and the values:

```razor title="Custom value text"
<SliderValue>
    <ValueContent Context="value">@value.FormattedValues[0] px</ValueContent>
</SliderValue>
```

### Marks

Render your own tick marks, placing each mark along the track at its share of the value range, as a percentage.

<demo name="slider/marks"></demo>

Marks are independent of the value's granularity: pair them with [`Step`](#steps) to snap the thumb to each mark.

### Thumb alignment

Set `ThumbAlignment="SliderThumbAlignment.Edge"` to inset the thumb so that its edge, not its centre, meets the edge of the control at the minimum and the maximum, instead of overhanging it as the default `Center` alignment does.

The slider measures the thumb in the browser to place it, so an inset thumb stays hidden until the slider is interactive. `SliderThumbAlignment.EdgeClientOnly` exists for parity with Base UI and behaves the same.

<demo name="slider/edge-alignment"></demo>

### Vertical

Set `Orientation="Orientation.Vertical"` on `SliderRoot` to build a vertical slider. Every part carries `data-orientation`, so the styles can swap the axes.

<demo name="slider/vertical"></demo>

### Controlled

Bind a `double?` with `@bind-Value`, or an `IReadOnlyList<double>?` with `@bind-Values` for a range slider. `OnValueChange` receives the new value and the change details, and can cancel the change; `OnValueCommitted` runs once the interaction settles, when the pointer is released and right after a key press:

```razor title="Controlled slider"
<SliderRoot @bind-Value="volume" OnValueCommitted="OnCommitted">
    <SliderControl>
        <SliderTrack>
            <SliderIndicator />
            <SliderThumb aria-label="Volume" />
        </SliderTrack>
    </SliderControl>
</SliderRoot>

@code {
    private double? volume = 50;
    private double savedVolume = 50;

    private void OnCommitted(ValueCommittedEventArgs<double> args)
    {
        savedVolume = args.Value;
    }
}
```

### Form integration

To use a slider in a form, give `SliderRoot` a `Name`:

```razor title="Using a slider in a form"
<Form>
    <SliderRoot Name="volume">
        <SliderLabel>Volume</SliderLabel>
        <SliderControl>
            <SliderTrack>
                <SliderIndicator />
                <SliderThumb />
            </SliderTrack>
        </SliderControl>
    </SliderRoot>
</Form>
```

For a multi-thumb range slider in a form, a [Fieldset](/components/fieldset) can provide the shared visible label while each thumb keeps its own `aria-label`:

```razor title="Using a fieldset with a multi-thumb slider"
<FieldRoot>
    <FieldsetRoot>
        <FieldsetLegend>Price range</FieldsetLegend>
        <SliderRoot DefaultValues="@(new double[] { 25, 75 })">
            <SliderControl>
                <SliderTrack>
                    <SliderIndicator />
                    <SliderThumb Index="0" aria-label="Minimum price" />
                    <SliderThumb Index="1" aria-label="Maximum price" />
                </SliderTrack>
            </SliderControl>
        </SliderRoot>
    </FieldsetRoot>
</FieldRoot>
```

Inside an `EditForm`, `@bind-Value` and `@bind-Values` also connect the slider to Blazor's `EditContext`.

## API reference

### Root

<api part="SliderRoot"></api>

### Label

<api part="SliderLabel"></api>

### Value

<api part="SliderValue"></api>

### Control

<api part="SliderControl"></api>

### Track

<api part="SliderTrack"></api>

### Indicator

<api part="SliderIndicator"></api>

### Thumb

<api part="SliderThumb"></api>
