---
title: Render function
subtitle: The slots that replace a part's element, and the component that gives your own components the same slots.
description: How the Render and RenderFunction slots of Iodine Headless Blazor parts work, what a render function receives, and RenderElement, the Blazor counterpart of Base UI's useRender.
---

Base UI's `render` prop replaces the element a part renders. Here it is two parameters on every part that renders an element, one for each of its forms. Base UI's `useRender` hook, which gives your own components a `render` prop, is the `RenderElement<TState>` component, in the `Iodine.Headless.Blazor.Rendering` namespace.

## The Render slot

`Render` takes a fragment with exactly one root element or component. The part renders that root in place of its own element, with the part's attributes merged into it: the root's own attributes win, its `class` comes first, and its event handlers run before the part's.

```razor title="Render"
<MenuItem>
    <Render><a href="/settings"></a></Render>
    <ChildContent>Settings</ChildContent>
</MenuItem>
```

Once you use `<Render>`, wrap the rest of the part's content in `<ChildContent>`.

A component works as the root if it accepts unmatched attributes (`[Parameter(CaptureUnmatchedValues = true)]`) and puts them on its element, the `id` included: the part's JavaScript finds its element by that `id`.

## The RenderFunction slot

`RenderFunction` is the function form: you render the element yourself, from what the part hands you. It receives a `RenderProps<TState>`, with three members:

- `Attributes`, an `IReadOnlyDictionary<string, object>`: everything the part would put on its element, merged. That is its data attributes, its own attributes and handlers, and your attributes, `class` and `style`.
- `State`, the part's state record, such as `SwitchRootState` or `ToggleState`.
- `ChildContent`, the content to render inside the element.

```razor title="RenderFunction"
<SwitchRoot>
    <RenderFunction Context="p">
        <span @attributes="p.Attributes" class="@(p.State.Checked ? "on" : "off")">@p.ChildContent</span>
    </RenderFunction>
</SwitchRoot>
```

Spread `Attributes` onto your root element, as above. The part merges nothing after your function returns, and Blazor does not merge an attribute you write beside `@attributes`: the one written last wins. Above, `class` comes after `@attributes`, so it replaces the classes in `Attributes`. To keep both, or to add a handler without replacing the part's, merge them with [`MergeProps.MergeDictionaries`](/utilities/merging-attributes).

Name the template's parameter with `Context` so it does not clash with another template's `context`. Supplying both `Render` and `RenderFunction` throws an `InvalidOperationException`.

## Building your own component

`RenderElement<TState>` renders one element through the same pipeline as the library's parts, so your own components can offer the same `Render` and `RenderFunction` slots. A `Text` component, for example, renders a `<p>` element by default, and its users can give it another element:

<demo name="render-function/custom-text"></demo>

`RenderElement` takes a `State`, which it projects to data attributes and hands to the render function. A state record is a `sealed partial record` marked `[PartState]`, and the source generator that comes with the package writes its projection: `true` becomes an empty `data-*` attribute, and an enum its kebab-case name. A component that has no state uses `RenderElement<EmptyState>` and omits `State`.

The render function form gives your users the element's attributes and your component's state, as a part's does:

<demo name="render-function/custom-counter"></demo>

Give `RenderElement` your component's own attributes through `Props`, a single dictionary. To combine your defaults with the attributes your users write on your component, capture those (`[Parameter(CaptureUnmatchedValues = true)]`) and merge the two with `MergeProps.MergeDictionaries`, your defaults first, as the demos above do. Your users' attributes then win, their `class` comes first, and their handlers run before yours.

## Element references

Base UI merges `ref`s. Here no references are merged: a part, and a `RenderElement`, has an `Element` property (`ElementReference?`) that you read through a `@ref` to it. It is set after the first render of the default or `Render` element, and stays `null` while `Enabled` is `false` and under a `RenderFunction`, where the element is yours. A component root you give to `Render` keeps its own `@ref`.

## The Render slot and polymorphism

The slots are mostly for composing behavior, and in most cases they should render the same tag as the default element. Rendering a different tag needs more care, because some of the part's default attributes may not be valid on the new element. `type="button"`, for example, is only valid on a `<button>`. The part cannot know what element your fragment renders until it renders it, so attributes like these need an explicit signal: a part that renders a `<button>` by default and is given another element, or the reverse, needs `NativeButton` set to match, as on [Button](/components/button).

## API reference

<api part="RenderElement"></api>
