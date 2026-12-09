---
title: Toolbar
subtitle: A container for grouping a set of buttons and controls.
description: An unstyled, accessible Blazor toolbar component that groups a set of buttons and controls.
---

<demo name="toolbar/hero"></demo>

## Usage guidelines

To ensure that toolbars are accessible and helpful, follow these guidelines:

- **Use inputs sparingly**: the left and right arrow keys both move the text insertion cursor in an input and move between the controls of a horizontal toolbar. When you put an input in a horizontal toolbar, use only one and place it last.

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<ToolbarRoot>
    <ToolbarButton />
    <ToolbarLink />
    <ToolbarSeparator />
    <ToolbarGroup>
        <ToolbarButton />
        <ToolbarButton />
    </ToolbarGroup>
    <ToolbarInput />
</ToolbarRoot>
```

## Examples

### Using with Menu

Every popup component with a trigger part can join a toolbar: give `ToolbarButton` the trigger to render in its place with `Render`. The button then behaves both as a toolbar item and as the trigger:

```razor title="Using popups with toolbar"
<ToolbarRoot>
    <MenuRoot TPayload="NoPayload">
        <ToolbarButton>
            <Render><MenuTrigger TPayload="NoPayload" /></Render>
            <ChildContent>Edit</ChildContent>
        </ToolbarButton>
        <MenuPortal>
            @* Compose the rest of the menu *@
        </MenuPortal>
    </MenuRoot>
</ToolbarRoot>
```

This applies to [Alert Dialog](/components/alert-dialog), [Dialog](/components/dialog), [Menu](/components/menu), [Popover](/components/popover) and [Select](/components/select), as the font picker in the example at the top of this page shows.

### Using with Tooltip

Unlike other popups, the toolbar item goes in the `Render` of `TooltipTrigger`:

```razor title="Using popups with toolbar"
<ToolbarRoot>
    <TooltipRoot TPayload="NoPayload">
        <TooltipTrigger TPayload="NoPayload">
            <Render><ToolbarButton /></Render>
            <ChildContent>Bold</ChildContent>
        </TooltipTrigger>
        <TooltipPortal>
            @* Compose the rest of the tooltip *@
        </TooltipPortal>
    </TooltipRoot>
</ToolbarRoot>
```

### Using with NumberField

To use a [Number Field](/components/number-field) in the toolbar, give `ToolbarInput` a `NumberFieldInput` to render in its place:

```razor title="Using NumberField with toolbar"
<ToolbarRoot>
    <NumberFieldRoot>
        <NumberFieldGroup>
            <NumberFieldDecrement />
            <ToolbarInput>
                <Render><NumberFieldInput /></Render>
            </ToolbarInput>
            <NumberFieldIncrement />
        </NumberFieldGroup>
    </NumberFieldRoot>
</ToolbarRoot>
```

## API reference

### Root

<api part="ToolbarRoot"></api>

### Button

<api part="ToolbarButton"></api>

### Link

<api part="ToolbarLink"></api>

### Input

<api part="ToolbarInput"></api>

### Group

<api part="ToolbarGroup"></api>

### Separator

<api part="ToolbarSeparator"></api>
