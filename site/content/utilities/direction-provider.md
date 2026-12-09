---
title: Direction Provider
subtitle: Enables right-to-left behavior for the components.
description: A Blazor direction provider component that enables right-to-left (RTL) behavior for Iodine Headless Blazor components.
---

<demo name="direction-provider/hero"></demo>

## Anatomy

Wrap it around your app or a group of components:

```razor title="Anatomy"
<DirectionProvider Direction="TextDirection.Rtl">
    @* Your app or a group of components *@
</DirectionProvider>
```

`DirectionProvider` lets the components inside it adjust their behavior to a right-to-left reading direction: the left and right arrow keys of a roving group such as a [Radio Group](/components/radio-group) or a [Toolbar](/components/toolbar) swap their meaning, a [Slider](/components/slider) fills from the right, and the anchored popups resolve their logical sides. The nearest provider applies, and `Direction` defaults to `TextDirection.Ltr`.

It does not affect HTML and CSS, and it renders no element of its own. Set the `dir="rtl"` attribute or the `direction: rtl` CSS property yourself, in your own markup, as the demo above does. The components never read `dir`: the provider is the only source of the direction.

Popups that a portal moves to the end of the `<body>` still read the provider they were declared in, because the direction travels through Blazor's component tree, not the DOM. The `dir` attribute of your own markup does not reach them there, so set `dir` on the popup or its positioner as well when its text should read right to left.

Base UI also has a `useDirection` hook for reading the direction in your own components. The port has no public counterpart: read the direction from your own state, the value you give the provider.

## API reference

<api part="DirectionProvider"></api>
