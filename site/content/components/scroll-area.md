---
title: Scroll Area
subtitle: A native scroll container with custom scrollbars.
description: An unstyled Blazor scroll area component that provides a native scroll container with custom scrollbars.
---

<demo name="scroll-area/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<ScrollAreaRoot>
    <ScrollAreaViewport>
        <ScrollAreaContent />
    </ScrollAreaViewport>
    <ScrollAreaScrollbar>
        <ScrollAreaThumb />
    </ScrollAreaScrollbar>
    <ScrollAreaCorner />
</ScrollAreaRoot>
```

## Examples

### Both scrollbars

Add a second `ScrollAreaScrollbar` with `Orientation="Orientation.Horizontal"`, and use `ScrollAreaCorner` to prevent the scrollbars from intersecting.

<demo name="scroll-area/both"></demo>

### Gradient scroll fade

Use the viewport overflow CSS variables to drive a CSS mask, which gradually increases the fade as the user scrolls away from the edges.

```css title="scroll-area.css"
.ScrollArea-Viewport {
  mask-image: linear-gradient(
    to bottom,
    transparent 0,
    black min(40px, var(--scroll-area-overflow-y-start)),
    black calc(100% - min(40px, var(--scroll-area-overflow-y-end, 40px))),
    transparent 100%
  );
  mask-repeat: no-repeat;
}
```

The variables are measured in the browser, so a prerendered page has none until the scroll area becomes interactive. A fallback in the end-side `var()` call keeps the mask visible before then:

```css title="Prerendering fallback"
var(--scroll-area-overflow-y-end, 40px);
```

When the fade is applied to `ScrollAreaViewport` itself, the variables can be used directly. However, inheritance to children is disabled, so they must explicitly opt in using the `inherit` keyword:

```css title="Child element opt-in"
.Child {
  --scroll-area-overflow-y-start: inherit;
  --scroll-area-overflow-y-end: inherit;
}
```

<demo name="scroll-area/scroll-fade"></demo>

## API reference

### Root

<api part="ScrollAreaRoot"></api>

### Viewport

<api part="ScrollAreaViewport"></api>

### Content

<api part="ScrollAreaContent"></api>

### Scrollbar

<api part="ScrollAreaScrollbar"></api>

### Thumb

<api part="ScrollAreaThumb"></api>

### Corner

<api part="ScrollAreaCorner"></api>
