---
title: Tooltip
subtitle: A popup that appears when an element is hovered or focused, showing a hint for sighted users.
description: An unstyled, accessible Blazor tooltip component that appears when an element is hovered or focused, showing a hint for sighted users.
---

<demo name="tooltip/hero"></demo>

## Usage guidelines

- **Prefer tooltips as visual labels only.** Tooltips are supplementary visual labels for sighted mouse and keyboard users. On their own they are not accessible to touch or screen reader users; see [Alternatives to tooltips](#alternatives-to-tooltips).
- **Give the trigger an accessible name.** A tooltip is visual only and does not label its trigger. Give the trigger an `aria-label` that closely matches the tooltip's content, so screen reader users hear the same thing.

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<TooltipProvider>
    <TooltipRoot TPayload="NoPayload">
        <TooltipTrigger />
        <TooltipPortal>
            <TooltipPositioner>
                <TooltipPopup>
                    <TooltipArrow />
                    <TooltipViewport />
                </TooltipPopup>
            </TooltipPositioner>
        </TooltipPortal>
    </TooltipRoot>
</TooltipProvider>
```

`TPayload` is the type of the data a trigger can pass to the popup. Write `NoPayload` when the tooltip takes none. `TooltipProvider` is optional: it sets the open and close delays of the tooltips inside it, and once one of them has opened, hovering another opens it at once, with no delay and no transition.

## Alternatives to tooltips

A tooltip should give non-essential clarity in a dense interface. A user who never sees it should not miss anything important.

Tooltips do not suit touch input. A mouse pointer can hover; on a touch screen there is no discoverable way to reveal a tooltip before tapping its trigger. iOS has no standard touch tooltip, and Android may show one on a long press, but on the web a long press usually opens the browser's context menu. For this reason tooltips are disabled on touch devices.

### Infotips

A popup that opens when an info icon is hovered should be a [Popover](/components/popover) with `OpenOnHover` set on its trigger, not a tooltip, so that touch and screen reader users can reach the content.

To choose between them, consider the **purpose** of the trigger: if it exists to open the popup, it is a popover; if its purpose is something else, it is a tooltip.

### Description text

Tooltips are not a reliable way to give important information to touch users or assistive technologies. If the description is needed to understand the element, do not hide it in a tooltip: show it inline, or use a [Popover](/components/popover) when space is short, so everyone can read it.

Because tooltips serve sighted mouse and keyboard users, the icons of icon-only triggers should make their purpose clear on their own, especially on small screens where a text label may be hidden.

A description that is not critical can still go in a tooltip, for extra clarity to sighted mouse and keyboard users.

### Contextual feedback messages

For a message that answers an action, use an anchored toast from the Toast component rather than a tooltip: it is announced to screen readers and can hold richer content.

## Examples

### Detached triggers

A tooltip can be opened by a trigger inside or outside `TooltipRoot`. For one-off interactions, put `TooltipTrigger` inside `TooltipRoot`, as in the example at the top of this page.

When it is not practical to define the tooltip's content next to its trigger, use a detached trigger: place the `TooltipTrigger` outside `TooltipRoot` and link them with a handle, a `TooltipHandle<TPayload>` created with `new`.

The handle's methods, `OpenAsync` and `CloseAsync`, need a `TooltipRoot` with the same handle to be rendered. Calls made while no root is attached are ignored; a root that renders again starts from a fresh state. Because a tooltip is anchored to its trigger, `OpenAsync` throws an `InvalidOperationException` for a trigger id that no trigger has.

```razor title="Detached triggers"
<TooltipTrigger Handle="@demoTooltip">Button</TooltipTrigger>

<TooltipRoot Handle="@demoTooltip">
    ...
</TooltipRoot>

@code {
    private readonly TooltipHandle<NoPayload> demoTooltip = new();
}
```

<demo name="tooltip/detached-triggers-simple"></demo>

### Multiple triggers

One tooltip can be opened by several triggers: give several detached triggers the same handle, or put several `TooltipTrigger` parts inside one `TooltipRoot`.

```razor title="Multiple triggers within the root"
<TooltipRoot TPayload="NoPayload">
    <TooltipTrigger>Trigger 1</TooltipTrigger>
    <TooltipTrigger>Trigger 2</TooltipTrigger>
    ...
</TooltipRoot>
```

```razor title="Multiple detached triggers"
<TooltipTrigger Handle="@demoTooltip">Trigger 1</TooltipTrigger>
<TooltipTrigger Handle="@demoTooltip">Trigger 2</TooltipTrigger>

<TooltipRoot Handle="@demoTooltip">
    ...
</TooltipRoot>
```

The tooltip can show different content depending on the trigger that opened it. Pass a `Payload` to each trigger and read it in the root's `PayloadContent`, whose context is the payload of the active trigger. The handle's type argument is the payload's type:

```razor title="Detached triggers with a payload"
<TooltipTrigger Handle="@demoTooltip" Payload="@("Trigger 1")">Trigger 1</TooltipTrigger>
<TooltipTrigger Handle="@demoTooltip" Payload="@("Trigger 2")">Trigger 2</TooltipTrigger>

<TooltipRoot Handle="@demoTooltip">
    <PayloadContent Context="payload">
        <TooltipPortal>
            <TooltipPositioner SideOffset="8">
                <TooltipPopup class="Tooltip-Popup">
                    <TooltipArrow class="Tooltip-Arrow" />
                    @if (payload is not null)
                    {
                        <span>Tooltip opened by @payload</span>
                    }
                </TooltipPopup>
            </TooltipPositioner>
        </TooltipPortal>
    </PayloadContent>
</TooltipRoot>

@code {
    private readonly TooltipHandle<string> demoTooltip = new();
}
```

### Controlled mode with multiple triggers

Control the open state from your own code with `@bind-Open` (or `Open` and `OnOpenChange`) on `TooltipRoot`. With several triggers, track which one is active with the root's `TriggerId` and each trigger's `id`.

There is no separate callback for the trigger: `OnOpenChange` receives the event details, whose `Trigger` is the trigger that started the change.

```razor title="Following the trigger"
<TooltipRoot Handle="@demoTooltip" Open="@open" TriggerId="@triggerId" OnOpenChange="HandleOpenChange">
    ...
</TooltipRoot>

@code {
    private bool open;
    private string? triggerId;

    private void HandleOpenChange(ValueChangeEventArgs<bool> args)
    {
        open = args.Value;
        triggerId = args.Details.Trigger?.Id;
    }
}
```

<demo name="tooltip/detached-triggers-controlled"></demo>

### Animating the tooltip

A tooltip can animate as it moves between triggers: its position, its size and its content.

#### Position and size

To animate the position, put CSS transitions on the `left`, `right`, `top` and `bottom` properties of the positioner. To animate the size, transition the popup's `width` and `height`.

#### Content

When different triggers show different content in the same tooltip, the content can animate too. Wrap it in `TooltipViewport`, which supports direction-aware animations. It renders a `div` with a `data-activation-direction` attribute giving the new trigger's position relative to the previous one: up to two space-separated tokens, one per axis, `left` or `right` and `up` or `down` (for example `right down`). Match one token with the `~=` selector, such as `[data-activation-direction~='right']`.

Inside the viewport, the content is wrapped in `div` elements with data attributes for styling:

- `data-current`: the visible content, or the incoming content during a transition.
- `data-previous`: the outgoing content during a transition.

Use them to style the enter and exit animations.

<demo name="tooltip/detached-triggers-full"></demo>

## API reference

### Provider

<api part="TooltipProvider"></api>

### Root

<api part="TooltipRoot"></api>

### Trigger

<api part="TooltipTrigger"></api>

### Portal

<api part="TooltipPortal"></api>

### Positioner

<api part="TooltipPositioner"></api>

### Popup

<api part="TooltipPopup"></api>

### Arrow

<api part="TooltipArrow"></api>

### Viewport

<api part="TooltipViewport"></api>

`TooltipViewport` is optional. Use it only when one popup is opened by several triggers, its content differs per trigger, and the switch between them is animated. Then set `width: var(--positioner-width)` and `height: var(--positioner-height)` on the positioner, so its size stays fixed during the transition; otherwise a size that follows the content can make the popup jitter or flip to another side.
