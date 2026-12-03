namespace Iodine.Headless.Rendering;

// ADR 04 Amendments 2026-12-03 (the review of the same day): a part whose browser-side module reads its open state from the
// applied render batch (`openSelector`) read an attribute the part renders, such as `data-open` or the Tabs panel's
// `inert`, which a consumer attribute of the same name overrides (RND-DOM-10): the module then saw an open state that
// never changed, and the part's exit never ran. The pipeline evaluates the part's own value of that attribute before the
// consumer's attributes are merged and writes this marker after the part's last word, so only the part decides it.
/// <summary>The open marker a part writes on its element for the browser-side modules that read its open state from the applied render batch.</summary>
internal static class TransitionsOpenMarker
{
    /// <summary>The marker's attribute, present exactly while the part renders itself open.</summary>
    public const string Attribute = "data-iodine-open";

    /// <summary>The selector the modules read the open state with: <c>[data-iodine-open]</c>.</summary>
    public const string Selector = "[" + Attribute + "]";

    /// <summary>Open while the part renders <c>data-open</c>.</summary>
    public static readonly Func<AttributeList, bool> DataOpen = static attributes => Rendered(attributes, "data-open");

    /// <summary>Open while the part renders <c>data-panel-open</c> (the Collapsible trigger).</summary>
    public static readonly Func<AttributeList, bool> DataPanelOpen = static attributes => Rendered(attributes, "data-panel-open");

    /// <summary>Open while the part renders <c>data-checked</c>.</summary>
    public static readonly Func<AttributeList, bool> DataChecked = static attributes => Rendered(attributes, "data-checked");

    /// <summary>Open while the part renders <c>data-checked</c> or <c>data-indeterminate</c> (the Checkbox indicator).</summary>
    public static readonly Func<AttributeList, bool> DataCheckedOrIndeterminate = static attributes => Rendered(attributes, "data-checked") || Rendered(attributes, "data-indeterminate");

    /// <summary>Open while the part renders <c>data-selected</c>.</summary>
    public static readonly Func<AttributeList, bool> DataSelected = static attributes => Rendered(attributes, "data-selected");

    /// <summary>Open while the part renders <c>data-visible</c>.</summary>
    public static readonly Func<AttributeList, bool> DataVisible = static attributes => Rendered(attributes, "data-visible");

    /// <summary>Open while the part does not render <c>inert</c> (the Tabs panel, TAB-DOM-15).</summary>
    public static readonly Func<AttributeList, bool> NotInert = static attributes => !Rendered(attributes, "inert");

    /// <summary>Writes or removes the marker after every other attribute of the render.</summary>
    /// <param name="attributes">The merged attributes, after the part's last word.</param>
    /// <param name="open">The part's own open state, evaluated before the consumer's attributes were merged.</param>
    public static void Write(AttributeList attributes, bool open)
    {
        if (open)
        {
            attributes.Set(Attribute, string.Empty);
        }
        else
        {
            attributes.Remove(Attribute);
        }
    }

    // An entry Blazor renders: present, and not the boolean false that omits it.
    private static bool Rendered(AttributeList attributes, string name) =>
        attributes.TryGetValue(name, out AttributeValue value) && value.HasValue && !(value.TryGetValue(out bool flag) && !flag);
}
