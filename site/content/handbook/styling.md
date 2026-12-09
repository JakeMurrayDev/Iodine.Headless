---
title: Styling
subtitle: A guide to styling the components with the styling approach you prefer.
description: Style Iodine Headless Blazor components with CSS classes, data attributes, CSS variables, Tailwind or global CSS.
---

The components are unstyled and include no CSS. They work with plain CSS, Tailwind or any other approach; you keep full control of your styles.

## Style hooks

### CSS classes

Every part that renders an HTML element accepts a `class` attribute, as any element does:

```razor title="Switch.razor"
<SwitchThumb class="SwitchThumb" />
```

`ClassValue` takes a function of the part's state instead, for classes that depend on it. When both are given, the `class` string comes first.

```razor title="Switch.razor"
<SwitchThumb ClassValue="@(state => state.Checked ? "checked" : "unchecked")" />
```

### Data attributes

The parts render data attributes for their states. A [Switch](/components/switch), for example, can be styled with its `[data-checked]` and `[data-unchecked]` attributes, among others.

```css title="app.css"
.SwitchThumb[data-checked] {
  background-color: green;
}
```

### CSS variables

Some parts set CSS variables, often with measurements for sizing or transforms. A [Popover](/components/popover)'s positioner, for example, sets `--available-height` and `--anchor-width`.

```css title="app.css"
.Popup {
  max-height: var(--available-height);
}
```

Each component's API reference lists its data attributes and CSS variables.

### Style attribute

Parts accept a `style` attribute too, and `StyleValue`, its function form:

```razor title="Switch.razor"
<SwitchThumb style="height: 100px" />
<SwitchThumb StyleValue="@(state => state.Checked ? "color: red" : "color: blue")" />
```

## Tailwind CSS

Put Tailwind classes on each part's `class` attribute. The data attributes work with Tailwind's `data-*` variants, such as `data-checked:` and `data-[side=top]:`.

```razor title="SongMenu.razor"
<MenuRoot TPayload="NoPayload">
    <MenuTrigger class="flex h-8 items-center justify-center border border-neutral-950 bg-white px-3 text-sm text-neutral-950 select-none hover:bg-neutral-100 data-pressed:bg-neutral-100">
        Song
    </MenuTrigger>
    <MenuPortal>
        <MenuPositioner class="outline-hidden" SideOffset="8">
            <MenuPopup class="origin-(--transform-origin) border border-neutral-950 bg-white py-1 text-neutral-950 transition data-ending-style:scale-95 data-ending-style:opacity-0 data-starting-style:scale-95 data-starting-style:opacity-0">
                <MenuItem class="flex cursor-default py-2 pr-8 pl-4 text-sm leading-4 outline-hidden select-none data-highlighted:bg-neutral-950 data-highlighted:text-white">
                    Add to Library
                </MenuItem>
                <MenuItem class="flex cursor-default py-2 pr-8 pl-4 text-sm leading-4 outline-hidden select-none data-highlighted:bg-neutral-950 data-highlighted:text-white">
                    Add to Playlist
                </MenuItem>
            </MenuPopup>
        </MenuPositioner>
    </MenuPortal>
</MenuRoot>
```

## CSS

Put your own class names on each part, then style them in a stylesheet:

```razor title="SongMenu.razor"
<MenuRoot TPayload="NoPayload">
    <MenuTrigger class="Menu-Button">Song</MenuTrigger>
    <MenuPortal>
        <MenuPositioner class="Menu-Positioner" SideOffset="8">
            <MenuPopup class="Menu-Popup">
                <MenuItem class="Menu-Item">Add to Library</MenuItem>
                <MenuItem class="Menu-Item">Add to Playlist</MenuItem>
            </MenuPopup>
        </MenuPositioner>
    </MenuPortal>
</MenuRoot>
```

Use a global stylesheet rather than Blazor's CSS isolation (`Component.razor.css`). Isolation scopes a rule to the elements of the component's own markup, which leaves out the elements the parts render, and a popup that a portal moves to the `<body>` is outside the component altogether. The CSS demos on this site use global stylesheets with prefixed class names, such as `.Menu-Popup`, for that reason.

The CSS demos also write their dark styles under `[data-theme='dark']`, the attribute this site's theme switch sets. In your own app, use whichever dark mode mechanism it has, such as `@media (prefers-color-scheme: dark)`.

### Constants for attribute and variable names

Every data attribute and CSS variable has a constant, in a class named after the part, for C# code that builds selectors or styles:

```csharp title="Styles.cs"
var selector = $".Item[{MenuItemDataAttributes.Highlighted}]";
var maxHeight = $"max-height: var({MenuPositionerCssVars.AvailableHeight})";
```
