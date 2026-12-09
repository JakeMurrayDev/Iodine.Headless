---
title: Navigation Menu
subtitle: A collection of links and menus for website navigation.
description: An unstyled, accessible Blazor navigation menu component that displays a collection of links and menus for website navigation.
---

<demo name="navigation-menu/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<NavigationMenuRoot TValue="string">
    <NavigationMenuList>
        <NavigationMenuItem>
            <NavigationMenuTrigger>
                <NavigationMenuIcon />
            </NavigationMenuTrigger>
            <NavigationMenuContent>
                <NavigationMenuLink />
            </NavigationMenuContent>
        </NavigationMenuItem>
    </NavigationMenuList>

    <NavigationMenuPortal>
        <NavigationMenuBackdrop />
        <NavigationMenuPositioner>
            <NavigationMenuPopup>
                <NavigationMenuArrow />
                <NavigationMenuViewport />
            </NavigationMenuPopup>
        </NavigationMenuPositioner>
    </NavigationMenuPortal>
</NavigationMenuRoot>
```

`TValue` is the type of the value that identifies the open item. `null` means closed, so it must accept `null`: a reference type such as `string`, or a nullable value type such as `int?`. An item without a `Value` is identified by a generated id, which needs `TValue="string"`.

## Examples

### Nested submenus

A `NavigationMenuRoot` can be nested within a higher-level `NavigationMenuContent` to create a multi-level navigation menu.

<demo name="navigation-menu/nested"></demo>

### Nested inline submenus

For second-level navigation that should stay in the same panel, omit the nested `NavigationMenuPortal` and render only `NavigationMenuList` and `NavigationMenuViewport`, with a `DefaultValue`.

<demo name="navigation-menu/nested-inline"></demo>

### Custom links

`NavigationMenuLink` renders an `<a>`, and Blazor's router already handles a click on it in an interactive app. Set `Active` on the link of the current page: it renders `aria-current="page"` and `data-active`.

To render another component in its place, such as Blazor's `NavLink`, use the `RenderFunction` slot and spread its `Attributes` onto that component:

```razor title="Rendering a NavLink"
<NavigationMenuLink href="components/dialog">
    <RenderFunction Context="link">
        <NavLink @attributes="link.Attributes">@link.ChildContent</NavLink>
    </RenderFunction>
    <ChildContent>Dialog</ChildContent>
</NavigationMenuLink>
```

### Large menus

When you have large menu content that doesn't fit in the viewport in some cases, you usually have two choices:

1. Compress the navigation menu content

You can change the layout of the navigation menu to render less content or be more compact by reducing the space it takes up.
If your content is flexible, you can use the `max-height` property on the popup to limit the height of the navigation menu to let it compress itself while preventing overflow.

```css title="Compact layout"
.NavigationMenu-Content,
.NavigationMenu-Popup {
  max-height: var(--available-height);
}
```

2. Make the navigation menu scrollable

```css title="Scrollable layout"
.NavigationMenu-Content,
.NavigationMenu-Popup {
  max-height: var(--available-height);
}

.NavigationMenu-Content {
  overflow-y: auto;
}
```

Native scrollbars are visible while transitioning content, so we recommend using the [Scroll Area](/components/scroll-area) component instead of native scrollbars to keep them hidden, which also allows the `NavigationMenuArrow` to be centered correctly.

## Closing animations

The popup stays rendered until its closing animation finishes.
To run the closing animation yourself, cast the details in `OnValueChange` to `OpenChangeEventDetails` and call `PreventUnmountOnClose()` when the value becomes `null`, then call the root's `Unmount()` once your animation has finished. Close the menu from your code with the root's `CloseAsync()` rather than by setting `Value` to `null`.

```razor title="Keeping the popup mounted after a close"
<NavigationMenuRoot TValue="string" @ref="menu" OnValueChange="HandleValueChange">
    ...
</NavigationMenuRoot>

@code {
    private NavigationMenuRoot<string>? menu;

    private void HandleValueChange(ValueChangeEventArgs<string?> args)
    {
        if (args.Value is null)
        {
            ((OpenChangeEventDetails)args.Details).PreventUnmountOnClose();
        }
    }

    // When the closing animation has finished: menu?.Unmount();
}
```

## API reference

### Root

<api part="NavigationMenuRoot"></api>

### List

<api part="NavigationMenuList"></api>

### Item

<api part="NavigationMenuItem"></api>

### Trigger

<api part="NavigationMenuTrigger"></api>

### Icon

<api part="NavigationMenuIcon"></api>

### Content

<api part="NavigationMenuContent"></api>

### Link

<api part="NavigationMenuLink"></api>

### Backdrop

<api part="NavigationMenuBackdrop"></api>

### Portal

<api part="NavigationMenuPortal"></api>

### Positioner

<api part="NavigationMenuPositioner"></api>

### Popup

<api part="NavigationMenuPopup"></api>

### Viewport

<api part="NavigationMenuViewport"></api>

### Arrow

<api part="NavigationMenuArrow"></api>
