namespace Iodine.Headless.Blazor.Rendering;

// ADR 04 Amendments 2026-12-03 (the review of the same day): a part whose browser-side module reads its open state from the
// applied render batch (`openSelector`) read an attribute the part renders, such as `data-open` or the Tabs panel's
// `inert`, which a consumer attribute of the same name overrides (RND-DOM-10): the module then saw an open state that
// never changed, and the part's exit never ran. The pipeline evaluates the part's predicate on its own attributes, before
// the consumer's are merged, and again on the final ones; only when they differ does it write the two markers, so an
// element the consumer does not override renders exactly what it rendered before. Each selector reads the part's own
// attribute unless the element is marked overridden, and the open marker then.
/// <summary>The open markers a part writes on its element when a consumer attribute changes the attribute its browser-side modules read its open state from.</summary>
internal static class TransitionsOpenMarker
{
    /// <summary>The marker present while the consumer's attributes change the part's open attribute.</summary>
    public const string Overridden = "data-iodine-overridden";

    /// <summary>The marker present, while the element is marked overridden, exactly while the part renders itself open.</summary>
    public const string Open = "data-iodine-open";

    /// <summary>The selector of a part whose open attribute is <c>data-open</c>.</summary>
    public const string DataOpenSelector = "[data-open]" + Unless + ", " + OpenMarker;

    /// <summary>The selector of a part whose open attribute is <c>data-panel-open</c> (the Collapsible trigger).</summary>
    public const string DataPanelOpenSelector = "[data-panel-open]" + Unless + ", " + OpenMarker;

    /// <summary>The selector of a part whose open attribute is <c>data-checked</c>.</summary>
    public const string DataCheckedSelector = "[data-checked]" + Unless + ", " + OpenMarker;

    /// <summary>The selector of the Checkbox indicator, open with <c>data-checked</c> or <c>data-indeterminate</c>.</summary>
    public const string DataCheckedOrIndeterminateSelector = "[data-checked]" + Unless + ", [data-indeterminate]" + Unless + ", " + OpenMarker;

    /// <summary>The selector of a part whose open attribute is <c>data-selected</c>.</summary>
    public const string DataSelectedSelector = "[data-selected]" + Unless + ", " + OpenMarker;

    /// <summary>The selector of a part whose open attribute is <c>data-visible</c>.</summary>
    public const string DataVisibleSelector = "[data-visible]" + Unless + ", " + OpenMarker;

    // TAB-DOM-15.
    /// <summary>The selector of the Tabs panel, open while it does not render <c>inert</c>.</summary>
    public const string NotInertSelector = ":not([inert])" + Unless + ", " + OpenMarker;

    private const string Unless = ":not([" + Overridden + "])";
    private const string OpenMarker = "[" + Open + "]";

    /// <summary>Open while the part renders <c>data-open</c>.</summary>
    public static readonly Func<AttributeList, bool> DataOpen = static attributes => Rendered(attributes, "data-open");

    /// <summary>Open while the part renders <c>data-panel-open</c>.</summary>
    public static readonly Func<AttributeList, bool> DataPanelOpen = static attributes => Rendered(attributes, "data-panel-open");

    /// <summary>Open while the part renders <c>data-checked</c>.</summary>
    public static readonly Func<AttributeList, bool> DataChecked = static attributes => Rendered(attributes, "data-checked");

    /// <summary>Open while the part renders <c>data-checked</c> or <c>data-indeterminate</c>.</summary>
    public static readonly Func<AttributeList, bool> DataCheckedOrIndeterminate = static attributes => Rendered(attributes, "data-checked") || Rendered(attributes, "data-indeterminate");

    /// <summary>Open while the part renders <c>data-selected</c>.</summary>
    public static readonly Func<AttributeList, bool> DataSelected = static attributes => Rendered(attributes, "data-selected");

    /// <summary>Open while the part renders <c>data-visible</c>.</summary>
    public static readonly Func<AttributeList, bool> DataVisible = static attributes => Rendered(attributes, "data-visible");

    /// <summary>Open while the part does not render <c>inert</c>.</summary>
    public static readonly Func<AttributeList, bool> NotInert = static attributes => !Rendered(attributes, "inert");

    // ADR 16 rule 7: a consumer that names neither marker leaves nothing to remove.
    /// <summary>Writes the markers after every other attribute of the render, or removes them.</summary>
    /// <param name="attributes">The merged attributes, after the part's last word.</param>
    /// <param name="open">The part's own open state, evaluated before the consumer's attributes were merged.</param>
    /// <param name="shown">The open state the merged attributes show, evaluated with the same predicate.</param>
    /// <param name="consumerMarked">
    /// Whether the consumer's attributes name either marker; otherwise neither can be in the list, which the render cleared,
    /// and nothing is removed.
    /// </param>
    public static void Write(AttributeList attributes, bool open, bool shown, bool consumerMarked)
    {
        if (open == shown)
        {
            if (consumerMarked)
            {
                attributes.Remove(Overridden);
                attributes.Remove(Open);
            }

            return;
        }

        attributes.Set(Overridden, string.Empty);
        if (open)
        {
            attributes.Set(Open, string.Empty);
        }
        else if (consumerMarked)
        {
            attributes.Remove(Open);
        }
    }

    // An entry Blazor renders: present, and not the boolean false that omits it.
    private static bool Rendered(AttributeList attributes, string name) =>
        attributes.TryGetValue(name, out AttributeValue value) && value.HasValue && !(value.TryGetValue(out bool flag) && !flag);
}
