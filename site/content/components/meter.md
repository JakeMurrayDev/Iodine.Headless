---
title: Meter
subtitle: A graphical display of a numeric value within a range.
description: An unstyled, accessible Blazor meter component that provides a graphical display of a numeric value.
---

<demo name="meter/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<MeterRoot Value="24">
    <MeterLabel />
    <MeterTrack>
        <MeterIndicator />
    </MeterTrack>
    <MeterValue />
</MeterRoot>
```

`MeterValue` shows the value as a whole percent of the range by default. Set `Format` on the root to a .NET numeric format string (and `Culture` to format it for another culture), or give `MeterValue` a `ValueContent` template to render something else:

```razor title="Formatting the value"
<MeterRoot Value="3.2" Max="8" Format="N1">
    <MeterLabel>Storage Used</MeterLabel>
    <MeterValue>
        <ValueContent Context="value">@value.FormattedValue GB</ValueContent>
    </MeterValue>
</MeterRoot>
```

## API reference

### Root

<api part="MeterRoot"></api>

### Track

<api part="MeterTrack"></api>

### Indicator

<api part="MeterIndicator"></api>

### Value

<api part="MeterValue"></api>

### Label

<api part="MeterLabel"></api>
