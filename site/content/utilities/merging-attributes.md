---
title: Merging attributes
subtitle: How the components combine your attributes with their own, and the utility that does it.
description: How Iodine Headless Blazor merges your attributes, classes, styles and event handlers with a part's own, and the MergeProps utility that does the same for your components.
---

A part puts its own attributes on its element: a role, ARIA attributes, data attributes, handlers. The attributes you write on the part are merged with those, so both reach the element. Base UI does this with its `mergeProps` utility. Here the parts merge for you, and the same merge is public as `MergeProps`, in the `Iodine.Headless.Blazor.Rendering` namespace, for your own components and for a [render function](/utilities/render-function).

## How merging works

When the same attribute comes from more than one place, the later one takes precedence. On a part, yours come after the part's own, and a [`Render`](/utilities/render-function) element's come after yours.

- For most attributes (everything except `class`, `style` and event handlers), the later value wins. An `id` or `aria-label` you write replaces the part's.
- `class` values are joined, the later one first. On a part, your `class` string comes first, then the result of `ClassValue`, then the part's own classes.
- `style` values are merged by property name, and the later one wins for a property both set.
- Event handlers are chained and run the later one first: yours, written as `@onclick` and the like, runs before the part's own.
- Element references are not merged. Take a `@ref` to the part and read its `Element` property instead.
- An attribute whose value is `null` is left out: Razor writes no attribute for it, so it cannot unset the part's attribute.

```razor title="Merged attributes"
<SwitchRoot id="notifications" class="Switch" @onclick="OnClick">
    <SwitchThumb class="Switch-Thumb" />
</SwitchRoot>
```

The switch's element keeps its `role="switch"`, its `aria-checked` and its data attributes, takes your `id` and `class`, and runs `OnClick` before its own click handler.

### Stopping a part's own handler

Call `PreventPartHandler()` on the event in your handler to stop the part's own handler for that one event. It does not prevent the browser's default action or stop the event from bubbling. Only the synchronous part of your handler counts, so call it before any `await`.

```razor title="Stopping a part's handler"
<Toggle @onclick="e => { if (locked) e.PreventPartHandler(); }">Favorite</Toggle>
```

Under a `RenderFunction`, the part hands you its attributes, handlers included, and merges nothing after you. Blazor does not merge either: when `@attributes` and an attribute you write on the same element have the same name, the one written last wins, so an `@onclick` after `@attributes` would replace the part's handler. Merge your handler in with `MergeProps.MergeDictionaries` instead, as this demo does: while the toggle is locked, its handler stops the toggle's own.

<demo name="merging-attributes/prevent-part-handler"></demo>

## The MergeProps utility

`MergeProps` applies the same rules to sets of attributes you hold yourself. It has two forms:

- `MergeProps.MergeDictionaries(…)` merges dictionaries of the shape `@attributes` takes, such as the `Attributes` a render function receives or the `Props` of a `RenderElement`. It takes any number of them, merged left to right, and skips a `null` one.
- `MergeProps.Merge(…)` merges `AttributeList`s, the library's typed attribute lists. It has overloads for two to five inputs, and one that takes any number (Base UI's `mergePropsN`).

```csharp title="Merging dictionaries"
var merged = MergeProps.MergeDictionaries(
    new Dictionary<string, object> { ["id"] = "a", ["dir"] = "ltr", ["class"] = "a" },
    new Dictionary<string, object> { ["id"] = "b", ["class"] = "b" });
// id is "b", dir is "ltr", class is "b a"
```

A handler is any entry whose name starts with `on` and whose value is an `EventCallback`, an `EventCallback<T>` or a delegate. Handlers are chained, the later one first, and a call to `PreventPartHandler()` stops the ones after it.

`MergeProps.MergeClassNames(ours, theirs)` and `MergeProps.MergeStyles(ours, theirs)` merge a single pair of `class` or `style` strings by the same rules.

## Passing a function instead of a list

Each input of `MergeProps.Merge` can be an `AttributeList` or an `AttributeGetter`: a function that receives the attributes merged so far, left to right, and returns a list. This is useful when the next attributes depend on what has already been merged.

The function's return value replaces everything merged up to that point. To keep a handler from the earlier inputs, call it yourself:

```csharp title="Chaining a handler in a function"
AttributeList merged = MergeProps.Merge(
    ours,
    (AttributeGetter)(accumulated =>
    {
        accumulated.TryGetValue("onclick", out AttributeValue previous);
        var next = new AttributeList();
        next.SetRange(accumulated);
        next.Set("onclick", new Func<MouseEventArgs, Task>(async e =>
        {
            // Call the earlier handler yourself.
            if (previous.IsHandler)
            {
                await previous.InvokeAsync(e);
            }

            // Your logic here
        }));
        return next;
    }));
```
