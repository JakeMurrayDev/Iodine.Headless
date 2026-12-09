---
title: Customization
subtitle: A guide to customizing the behavior of the components.
description: Customize the behavior of Iodine Headless Blazor components with event details, cancelling changes, allowing propagation, stopping a part's own handler, and controlled state.
---

## Change events

Change events such as `OnOpenChange`, `OnValueChange` and `OnPressedChange` are the components' own, as in Base UI. They can be raised by various DOM events, by effects, or by the component itself.

Each is an `EventCallback<ValueChangeEventArgs<T>>`. The argument carries the new value in `Value` and the event details in `Details`:

```razor title="Change event signatures"
OnOpenChange="@((ValueChangeEventArgs<bool> args) => ...)"
OnValueChange="@((ValueChangeEventArgs<double?> args) => ...)"
OnPressedChange="@((ValueChangeEventArgs<bool> args) => ...)"
```

The details let you customize the change, and let you run side effects depending on the reason or the DOM event that caused it.

```csharp title="ChangeEventDetails"
public class ChangeEventDetails
{
    public EventReason Reason { get; }
    public EventSnapshot Event { get; }
    public EventTrigger? Trigger { get; }
    public bool IsCanceled { get; }
    public bool IsPropagationAllowed { get; }
    public void Cancel();
    public void AllowPropagation();
}
```

- `Reason` says why the change happened, which can be useful to run certain side effects only for some causes. It is an `EventReason` enum, such as `EventReason.TriggerPress`, `EventReason.EscapeKey` or `EventReason.OutsidePress`, so your editor lists the values; `ToLiteral()` gives Base UI's string, such as `"escape-key"`.
- `Event` is a snapshot of the DOM event that caused the change: its type, key, modifier keys, pointer type and target. On Blazor Server the DOM event itself is gone by the time C# runs, so the snapshot is what reaches you.
- `Trigger` is the trigger that started the change, for the popups that have triggers.
- `Cancel()` stops the component from changing its internal state.
- `AllowPropagation()` lets the DOM event propagate in cases where the component stops its propagation.
- `IsCanceled` indicates whether the change has been canceled.
- `IsPropagationAllowed` indicates whether the DOM event is allowed to propagate.

Some components extend the details: `OnOpenChange`'s are an `OpenChangeEventDetails` with `PreventUnmountOnClose()` (see [Animation](/handbook/animation)), and Tabs and Slider have their own fields. Cast `args.Details` to reach them.

Decide in the synchronous part of the handler: a `Cancel()` or `AllowPropagation()` after the handler's first `await` comes too late.

### Canceling a change

A change can be canceled with the `Cancel()` method on the details:

```razor title="Prevent a tooltip from closing when pressing the trigger"
<TooltipRoot TPayload="NoPayload" OnOpenChange="OnOpenChange">
    ...
</TooltipRoot>

@code {
    private void OnOpenChange(ValueChangeEventArgs<bool> args)
    {
        if (args.Details.Reason == EventReason.TriggerPress)
        {
            // Stop the open change (false) from happening.
            args.Details.Cancel();
        }
    }
}
```

This lets you leave the component uncontrolled, as its internal state is prevented from updating. This is an alternative to controlling the component with your own state and guarding the updates conditionally. On a controlled component, a canceled change does not reach `@bind` either.

### Allowing propagation of the DOM event

In most components, pressing the Escape key stops the propagation of the event so parent popups don't close at the same time. This can be customized with the `AllowPropagation()` method:

```razor title="Allowing propagation of the event"
<TooltipRoot TPayload="NoPayload" OnOpenChange="OnOpenChange">
    ...
</TooltipRoot>

@code {
    private void OnOpenChange(ValueChangeEventArgs<bool> args)
    {
        if (args.Details.Reason == EventReason.EscapeKey)
        {
            // Allow the DOM event to propagate.
            args.Details.AllowPropagation();
        }
    }
}
```

On WebAssembly, the components ask your handler while the Escape key's event is still being dispatched, as in Base UI. On Blazor Server your decision arrives a round trip after the event has finished, so the components apply a fixed policy instead: they stop the Escape key's propagation whenever the popup is the innermost open one. A `Cancel()` of an Escape close still keeps the popup open on both render modes.

## Stopping a part's own handler

To stop a part from handling a DOM event, such as a click, call `PreventPartHandler()` on the event arguments from your own handler. It is Base UI's `preventBaseUIHandler()`:

```razor title="Prevent the part's default behavior"
<NumberFieldInput @onpaste="@(e => e.PreventPartHandler())" />
```

Your handler runs before the part's, so the part sees the call and skips its own handling of that one event. It does not prevent the browser's default action or stop propagation.

This should be used as an escape hatch in cases where there isn't a parameter yet to customize the behavior. Call it before the handler's first `await`. Some behaviors run in the browser rather than in a C# handler, such as a composite's arrow-key navigation: on WebAssembly the parts ask your handler first, as in Base UI, but on Blazor Server the browser handles the key without waiting for C#, so the call has no effect on them.

Blazor's `@onclick:preventDefault` and `@onclick:stopPropagation` directives are not supported on parts; the components decide those in the browser.

## Controlling components with state

Change events let you control a component with your own state.

Components are uncontrolled by default, meaning that they manage their own state internally.

```razor title="Uncontrolled dialog"
<DialogRoot TPayload="NoPayload">
    <DialogTrigger>Open</DialogTrigger> @* Opens the dialog when clicked. *@
</DialogRoot>
```

A component is controlled when you pass it a value, such as `Open` or `Value`, at its first render. `@bind-Open` or `@bind-Value` passes the value and keeps your field in step with the component's changes; `OnOpenChange` or `OnValueChange` can sit beside it to inspect or cancel each change.

For instance, you can open a [Dialog](/components/dialog) after a timeout, without a trigger:

```razor title="Controlled dialog"
<DialogRoot TPayload="NoPayload" @bind-Open="open">
    No trigger is needed in this case.
</DialogRoot>

@code {
    private bool open;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await Task.Delay(1000);
            open = true;
            StateHasChanged();
        }
    }
}
```

This also allows you to read the state of the component outside of the Root. A component stays controlled or uncontrolled for its lifetime: don't switch between the two. See [Coming from Base UI](/overview/coming-from-base-ui) for the full set of value parameters.
