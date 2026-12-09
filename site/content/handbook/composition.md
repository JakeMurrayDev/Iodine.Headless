---
title: Composition
subtitle: A guide to composing the components with your own Razor components.
description: Compose Iodine Headless Blazor parts with your own Razor components, nest them, and change the element a part renders with Render and RenderFunction.
---

Base UI composes its parts through one `render` prop. Its two forms are two parameters here: `Render`, which takes an element or a component, and `RenderFunction`, which takes a template that receives the part's attributes and state. A part accepts one or the other, not both.

## Composing your own components

Use `Render` to compose a part with your own Razor component.

For example, most triggers render a `<button>` by default. The snippet below shows how to use a custom button instead. Once a part has a `<Render>` slot, its content goes in `<ChildContent>`:

```razor title="Index.razor"
<MenuTrigger TPayload="NoPayload">
    <Render><MyButton Size="md" /></Render>
    <ChildContent>Open menu</ChildContent>
</MenuTrigger>
```

The part passes its attributes (`id`, `class`, `aria-*`, `data-*`, its event handlers) to your component as parameters, and its child content as `ChildContent` when your component has none of its own. Your component must accept the attributes it does not declare, with `CaptureUnmatchedValues`, and put them all on its underlying element:

```razor title="MyButton.razor"
<button data-size="@Size" @attributes="AdditionalAttributes">@ChildContent</button>

@code {
    [Parameter]
    public string Size { get; set; } = "md";

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}
```

The `id` matters most: the part's JavaScript finds its element by the `id` it passes, so the attributes must reach the element unchanged.

## Composing multiple components

In situations where you need to compose several parts with a custom component, `Render` slots can be nested as deeply as necessary: a part given as the `Render` of another receives that part's attributes and passes them on, merged with its own. Working with Tooltip is a common example.

```razor title="Index.razor"
<DialogRoot TPayload="NoPayload">
    <MenuRoot TPayload="NoPayload">
        <TooltipRoot TPayload="NoPayload">
            <TooltipTrigger TPayload="NoPayload">
                <Render>
                    <DialogTrigger TPayload="NoPayload">
                        <Render>
                            <MenuTrigger TPayload="NoPayload">
                                <Render><MyButton Size="md" /></Render>
                                <ChildContent>Open menu</ChildContent>
                            </MenuTrigger>
                        </Render>
                    </DialogTrigger>
                </Render>
            </TooltipTrigger>
            <TooltipPortal>...</TooltipPortal>
        </TooltipRoot>
        <MenuPortal>...</MenuPortal>
    </MenuRoot>
    <DialogPortal>...</DialogPortal>
</DialogRoot>
```

## Changing the default rendered element

You can also use `Render` to override the element a part renders.

For example, `AccordionHeader` renders an `<h3>` element by default. The snippet below shows how to render it as an `<h2>` element so that it fits the heading hierarchy of the page.

```razor title="Faq.razor"
<AccordionRoot TValue="string">
    <AccordionItem>
        <AccordionHeader>
            <Render><h2></h2></Render>
            <ChildContent>
                <AccordionTrigger>What is Iodine Headless Blazor?</AccordionTrigger>
            </ChildContent>
        </AccordionHeader>
        <AccordionPanel>A library of unstyled Blazor components, ported from Base UI.</AccordionPanel>
    </AccordionItem>
</AccordionRoot>
```

The part merges its attributes into the element you give: your attributes win over the part's, your `class` comes first, and your event handlers run before the part's.

Each component renders the most appropriate element by default, and in most cases, rendering a different element is recommended only on a case-by-case basis. A part that renders a `<button>` by default and is given another element, or the reverse, needs `NativeButton` set to match.

## Render function

`RenderFunction` gives you complete control over the element: it receives a `RenderProps<TState>` with the part's merged `Attributes`, its `State` and its `ChildContent`, and you render the element yourself. Spread `Attributes` onto your root element. It also allows you to render different content based on the component's state.

```razor title="Switch.razor"
<SwitchThumb>
    <RenderFunction Context="thumb">
        <span @attributes="thumb.Attributes">
            @if (thumb.State.Checked)
            {
                <CheckedIcon />
            }
            else
            {
                <UncheckedIcon />
            }
        </span>
    </RenderFunction>
</SwitchThumb>
```

Name the template's parameter with `Context`, as above, so it does not clash with another template's `context`. A part's `@ref` gives no element (`Element` is `null`) while it uses `RenderFunction`, because the element is yours; the part's JavaScript finds it by its `id`.

For your own components that need the same pipeline (`Render`, `RenderFunction`, state data attributes and attribute merging), the library exposes `RenderElement<TState>` and `MergeProps` in the `Iodine.Headless.Blazor.Rendering` namespace; see [Render function](/utilities/render-function) and [Merging attributes](/utilities/merging-attributes).
