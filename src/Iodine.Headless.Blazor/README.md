# Iodine.Headless.Blazor

Headless, accessible UI primitives for Blazor Server and Blazor WebAssembly. An unofficial port of [MUI Base UI](https://base-ui.com/) v1.9.0: the same components, behaviour, keyboard handling, ARIA, `data-*` attributes and CSS variables, written for Razor. Parts ship unstyled; you bring the CSS (plain CSS, CSS modules or Tailwind).

Requires the .NET 11 SDK (`11.0.100` or later).

**Documentation, live demos and API reference:** <https://jakemurraydev.github.io/Iodine.Headless.Blazor/>

**Release candidate.** `1.0.0-rc.1` is the first version on NuGet. The API may still change before `1.0.0`; please report bugs, and any difference from Base UI v1.9.0's behaviour, in the [issue tracker](https://github.com/JakeMurrayDev/Iodine.Headless.Blazor/issues).

## Get started

1. Install the package. While only release candidates are on NuGet, add `--prerelease`:

   ```bash
   dotnet add package Iodine.Headless.Blazor --prerelease
   ```

2. Register the services in `Program.cs` (the server host for Blazor Server, the client project for WebAssembly):

   ```csharp
   builder.Services.AddIodineHeadlessBlazor();
   ```

3. Import the namespace in `_Imports.razor`:

   ```razor
   @using Iodine.Headless.Blazor
   ```

No `<script>` tag is needed: the JavaScript ships as static web assets under `_content/Iodine.Headless.Blazor/` and loads through Blazor's JavaScript initializer. Parts need an interactive render mode (Server, WebAssembly or Auto): under static server rendering they render their markup and nothing else.

Parts ship with no styles: style them with any CSS, keyed on the `data-*` state attributes and CSS variables each part exposes. See [Styling](https://jakemurraydev.github.io/Iodine.Headless.Blazor/handbook/styling/).

## Example

```razor
<CollapsibleRoot @bind-Open="open">
    <CollapsibleTrigger class="trigger">Recovery keys</CollapsibleTrigger>
    <CollapsiblePanel class="panel">
        <p>alien-bean-pasta</p>
    </CollapsiblePanel>
</CollapsibleRoot>

<PopoverRoot TPayload="NoPayload">
    <PopoverTrigger>Notifications</PopoverTrigger>
    <PopoverPortal>
        <PopoverPositioner SideOffset="8">
            <PopoverPopup class="popup">
                <PopoverArrow />
                <PopoverTitle>Notifications</PopoverTitle>
                <PopoverDescription>You are all caught up.</PopoverDescription>
            </PopoverPopup>
        </PopoverPositioner>
    </PopoverPortal>
</PopoverRoot>

@code {
    private bool open;
}
```

## Coming from Base UI

Base UI's documentation applies to behaviour, anatomy and styling. The translation to Razor follows a few fixed rules:

- `<Popover.Trigger>` is `<PopoverTrigger>`; props are PascalCase parameters (`sideOffset` → `SideOffset`).
- `checked` / `onCheckedChange` / `defaultChecked` are `@bind-Checked`, `OnCheckedChange` and `DefaultChecked`; the change callback receives `ValueChangeEventArgs<T>` with `Value` and `Details` (`Details.Cancel()`, `Details.Reason`).
- `className` is `class`, or `ClassValue` for the function form; `render` is the `Render` or `RenderFunction` parameter.
- Popup Roots and Triggers take a `TPayload` type parameter: write `TPayload="NoPayload"` when you pass no payload.

The full guide, with every mapping and examples, is in this package at `docs/base-ui-to-iodine.md` and online: [From Base UI to Iodine.Headless.Blazor](https://github.com/JakeMurrayDev/Iodine.Headless.Blazor/blob/main/docs/guides/base-ui-to-iodine.md).

## Components

Accordion, Alert Dialog, Autocomplete, Avatar, Button, Checkbox, Checkbox Group, Collapsible, Combobox, Context Menu, Dialog, Drawer, Field, Fieldset, Form, Input, Menu, Menubar, Meter, Navigation Menu, Number Field, OTP Field, Popover, Preview Card, Progress, Radio, Radio Group, Scroll Area, Select, Separator, Slider, Switch, Tabs, Toast, Toggle, Toggle Group, Toolbar, Tooltip; plus `DirectionProvider`, `CspProvider` and `RenderElement<TState>` (Base UI's `useRender`).

## Links

- [Documentation site](https://jakemurraydev.github.io/Iodine.Headless.Blazor/): every component with demos and its API reference
- [Repository and sample application](https://github.com/JakeMurrayDev/Iodine.Headless.Blazor)
- [Component behaviour contracts](https://github.com/JakeMurrayDev/Iodine.Headless.Blazor/tree/main/docs/components)
- Licence: MIT. Third-party notices are in `THIRD-PARTY-NOTICES.md` in this package.

This project is not affiliated with or endorsed by MUI.
