---
title: Switch
subtitle: A control that indicates whether a setting is on or off.
description: An unstyled, accessible Blazor switch component that indicates whether a setting is on or off.
---

<demo name="switch/hero"></demo>

## Usage guidelines

- **Form controls must have an accessible name**: give it one with a `<label>` element or the `Field` component. See [Labeling a switch](#labeling-a-switch).

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<SwitchRoot>
    <SwitchThumb />
</SwitchRoot>
```

## Examples

### Labeling a switch

An enclosing `<label>` is the simplest labeling pattern:

```razor title="Wrapping a label around a switch"
<label>
    <SwitchRoot />
    Notifications
</label>
```

### Rendering as a native button

By default, `SwitchRoot` renders a `<span>` element, so that an enclosing label works. Render the switch as a native button when you use a sibling label (`for` and `id`):

```razor title="Sibling label pattern with a native button"
<div>
    <label for="notifications-switch">Notifications</label>
    <SwitchRoot id="notifications-switch" NativeButton="true">
        <Render><button></button></Render>
        <ChildContent><SwitchThumb /></ChildContent>
    </SwitchRoot>
</div>
```

A native button inside a wrapping label also works with `RenderFunction`, which places the hidden input outside the label and so keeps the HTML valid:

```razor title="Render function"
<SwitchRoot NativeButton="true">
    <RenderFunction Context="props">
        <label>
            <button @attributes="props.Attributes"></button>
            Notifications
        </label>
    </RenderFunction>
</SwitchRoot>
```

### Controlled

Bind the value with `@bind-Checked`, or set `DefaultChecked` and leave the switch to keep its own state. `OnCheckedChange` receives the new value and the event details, and can cancel the change:

```razor title="Controlled switch"
<SwitchRoot @bind-Checked="notifications" OnCheckedChange="OnChange">
    <SwitchThumb />
</SwitchRoot>

@code {
    private bool notifications;

    private void OnChange(ValueChangeEventArgs<bool> args)
    {
        if (locked)
        {
            args.Details.Cancel();
        }
    }

    private bool locked;
}
```

### Form integration

Use a Field to handle the label and the form integration:

```razor title="Using a switch in a form"
<Form>
    <FieldRoot Name="notifications">
        <FieldLabel>
            <SwitchRoot />
            Notifications
        </FieldLabel>
    </FieldRoot>
</Form>
```

Inside an `EditForm`, `@bind-Checked` also connects the switch to Blazor's `EditContext`, so `DataAnnotationsValidator` and `ValidationMessage` work with it.

## API reference

### Root

<api part="SwitchRoot"></api>

### Thumb

<api part="SwitchThumb"></api>
