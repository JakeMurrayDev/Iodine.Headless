---
title: Preview Card
subtitle: A link that shows a destination preview without interrupting keyboard or screen reader navigation.
description: An unstyled, accessible Blazor preview card component for a link that shows a destination preview without interrupting keyboard or screen reader navigation.
---

<demo name="preview-card/hero"></demo>

## Usage guidelines

- **Protect screen reader users' current context.** Exposing each preview to screen readers would make them go through its contents before they could continue through the page, breaking their context again and again. Keep the link as the only accessible interface, and put everything the preview shows at its destination.
- **Keep the popup's content supplementary.** Do not put unique or essential information in the popup unless the linked page has it too. For the reason above, a preview card's content cannot be reached by touch, keyboard or screen reader: it is a visual [progressive enhancement](https://developer.mozilla.org/en-US/docs/Glossary/Progressive_Enhancement) for sighted mouse and keyboard users only.

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<PreviewCardRoot TPayload="NoPayload">
    <PreviewCardTrigger />
    <PreviewCardPortal>
        <PreviewCardBackdrop />
        <PreviewCardPositioner>
            <PreviewCardPopup>
                <PreviewCardArrow />
                <PreviewCardViewport />
            </PreviewCardPopup>
        </PreviewCardPositioner>
    </PreviewCardPortal>
</PreviewCardRoot>
```

`TPayload` is the type of the data a trigger can pass to the popup. Write `NoPayload` when the preview card takes none. `PreviewCardTrigger` renders an `a` element and adds no `href` of its own: give it one, so it is a link keyboard users can reach.

## Examples

### Detached triggers

A preview card can be opened by a trigger inside or outside `PreviewCardRoot`. For one-off interactions, put `PreviewCardTrigger` inside `PreviewCardRoot`, as in the example at the top of this page.

When it is not practical to define the preview card's content next to its trigger, use a detached trigger: place the `PreviewCardTrigger` outside `PreviewCardRoot` and link them with a handle, a `PreviewCardHandle<TPayload>` created with `new`.

The handle's methods, `OpenAsync` and `CloseAsync`, need a `PreviewCardRoot` with the same handle to be rendered. Calls made while no root is attached are ignored; a root that renders again starts from a fresh state. Because a preview card is anchored to its trigger, `OpenAsync` throws an `InvalidOperationException` for a trigger id that no trigger has.

```razor title="Detached triggers"
<PreviewCardTrigger Handle="@demoPreviewCard" href="#">Link</PreviewCardTrigger>

<PreviewCardRoot Handle="@demoPreviewCard">
    ...
</PreviewCardRoot>

@code {
    private readonly PreviewCardHandle<NoPayload> demoPreviewCard = new();
}
```

<demo name="preview-card/detached-triggers-simple"></demo>

### Multiple triggers

One preview card can be opened by several triggers: give several detached triggers the same handle, or put several `PreviewCardTrigger` parts inside one `PreviewCardRoot`.

```razor title="Multiple triggers within the root"
<PreviewCardRoot TPayload="NoPayload">
    <PreviewCardTrigger href="#">Trigger 1</PreviewCardTrigger>
    <PreviewCardTrigger href="#">Trigger 2</PreviewCardTrigger>
    ...
</PreviewCardRoot>
```

```razor title="Multiple detached triggers"
<PreviewCardTrigger Handle="@demoPreviewCard" href="#">Trigger 1</PreviewCardTrigger>
<PreviewCardTrigger Handle="@demoPreviewCard" href="#">Trigger 2</PreviewCardTrigger>

<PreviewCardRoot Handle="@demoPreviewCard">
    ...
</PreviewCardRoot>
```

The preview card can show different content depending on the trigger that opened it. Pass a `Payload` to each trigger and read it in the root's `PayloadContent`, whose context is the payload of the active trigger. The handle's type argument is the payload's type:

```razor title="Detached triggers with a payload"
<PreviewCardTrigger Handle="@demoPreviewCard" Payload="@("Trigger 1")" href="#">Trigger 1</PreviewCardTrigger>
<PreviewCardTrigger Handle="@demoPreviewCard" Payload="@("Trigger 2")" href="#">Trigger 2</PreviewCardTrigger>

<PreviewCardRoot Handle="@demoPreviewCard">
    <PayloadContent Context="payload">
        <PreviewCardPortal>
            <PreviewCardPositioner SideOffset="8">
                <PreviewCardPopup>
                    @if (payload is not null)
                    {
                        <span>Preview card opened by @payload</span>
                    }
                </PreviewCardPopup>
            </PreviewCardPositioner>
        </PreviewCardPortal>
    </PayloadContent>
</PreviewCardRoot>

@code {
    private readonly PreviewCardHandle<string> demoPreviewCard = new();
}
```

A payload can be any type, markup included: the demos below pass each card's content as a `RenderFragment`.

### Controlled mode with multiple triggers

Control the open state from your own code with `@bind-Open` (or `Open` and `OnOpenChange`) on `PreviewCardRoot`. With several triggers, track which one is active with the root's `TriggerId` and each trigger's `id`.

There is no separate callback for the trigger: `OnOpenChange` receives the event details, whose `Trigger` is the trigger that started the change.

```razor title="Following the trigger"
<PreviewCardRoot Handle="@demoPreviewCard" Open="@open" TriggerId="@triggerId" OnOpenChange="HandleOpenChange">
    ...
</PreviewCardRoot>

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

<demo name="preview-card/detached-triggers-controlled"></demo>

### Animating the preview card

A preview card can animate as it moves between triggers: its position, its size and its content.

#### Position and size

To animate the position, put CSS transitions on the `left`, `right`, `top` and `bottom` properties of the positioner. To animate the size, transition the popup's `width` and `height`.

#### Content

When different triggers show different content in the same preview card, the content can animate too. Wrap it in `PreviewCardViewport`, which supports direction-aware animations. It renders a `div` with a `data-activation-direction` attribute giving the new trigger's position relative to the previous one: up to two space-separated tokens, one per axis, `left` or `right` and `up` or `down` (for example `right down`). Match one token with the `~=` selector, such as `[data-activation-direction~='right']`.

Inside the viewport, the content is wrapped in `div` elements with data attributes for styling:

- `data-current`: the visible content, or the incoming content during a transition.
- `data-previous`: the outgoing content during a transition.

Use them to style the enter and exit animations.

<demo name="preview-card/detached-triggers-full"></demo>

## API reference

### Root

<api part="PreviewCardRoot"></api>

### Trigger

<api part="PreviewCardTrigger"></api>

### Portal

<api part="PreviewCardPortal"></api>

### Backdrop

<api part="PreviewCardBackdrop"></api>

### Positioner

<api part="PreviewCardPositioner"></api>

### Popup

<api part="PreviewCardPopup"></api>

### Viewport

<api part="PreviewCardViewport"></api>

`PreviewCardViewport` is optional. Use it only when one popup is opened by several triggers, its content differs per trigger, and the switch between them is animated. Then set `width: var(--positioner-width)` and `height: var(--positioner-height)` on the positioner, so its size stays fixed during the transition; otherwise a size that follows the content can make the popup jitter or flip to another side.

### Arrow

<api part="PreviewCardArrow"></api>
