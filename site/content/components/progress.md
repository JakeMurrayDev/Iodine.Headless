---
title: Progress
subtitle: Displays the status of a task that takes a long time.
description: An unstyled, accessible Blazor progress bar component that displays the status of a task that takes a long time.
---

<demo name="progress/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<ProgressRoot Value="value">
    <ProgressLabel />
    <ProgressTrack>
        <ProgressIndicator />
    </ProgressTrack>
    <ProgressValue />
</ProgressRoot>
```

`Value` is a `double?`: `null` means the amount of work is unknown, and every part then carries `data-indeterminate` instead of `data-progressing` or `data-complete`. `ProgressValue` shows the value as a whole percent of the range by default; set `Format` and `Culture` on the root, or give it a `ValueContent` template, to render something else.

## API reference

### Root

<api part="ProgressRoot"></api>

### Track

<api part="ProgressTrack"></api>

### Indicator

<api part="ProgressIndicator"></api>

### Value

<api part="ProgressValue"></api>

### Label

<api part="ProgressLabel"></api>
