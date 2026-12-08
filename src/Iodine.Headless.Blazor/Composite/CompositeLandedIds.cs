namespace Iodine.Headless.Blazor;

// DP 10-115 (d), chosen by the user 2026-11-30 (issue 115; the Composite/ grant, a new file only). A composite item that a
// component substitutes passes the substitute its id, and C# registers the item and attaches its handles by that id (ADR 04
// Amendments 2026-10-22). A substitute that puts a received id on another element than its root (a non-native SwitchRoot
// or CheckboxRoot, whose id goes to its hidden input, SWT-API-11, CHK-API-14) reports the id that landed on its root
// instead, so the item registers the element Base UI's ref reaches (the landed-id precedent of RND-DOM-54's note of
// 2026-11-24, issue 249). The host is the composite's own context, which the substitute already receives: Blazor gives a
// cascaded value to a parameter of any type it is assignable to, so no cascade is added.
/// <summary>Represents a composite whose items can learn the id that lands on a component substitute's root element.</summary>
internal interface ICompositeLandedIdHost
{
    /// <summary>Gets the ids that the composite's items passed to their substitutes.</summary>
    /// <value>The registry the items register in and the substitutes report to.</value>
    CompositeLandedIds LandedIds { get; }
}

/// <summary>
/// Represents the ids a composite's items passed to their component substitutes, each with the callback that receives the
/// id that landed on the substitute's root element.
/// </summary>
internal sealed class CompositeLandedIds
{
    private readonly Dictionary<string, Action<string>> items = new(StringComparer.Ordinal);

    /// <summary>Registers the id an item passes to its substitute, replacing an earlier registration of the same id.</summary>
    /// <param name="passedId">The id the item passes.</param>
    /// <param name="landed">The callback that receives the id that landed on the substitute's root element.</param>
    public void Register(string passedId, Action<string> landed)
    {
        items[passedId] = landed;
    }

    /// <summary>Removes the registration of an id, when it is still the given callback's.</summary>
    /// <param name="passedId">The id the item passed.</param>
    /// <param name="landed">The callback the item registered.</param>
    public void Unregister(string passedId, Action<string> landed)
    {
        if (items.TryGetValue(passedId, out Action<string>? current) && current == landed)
        {
            items.Remove(passedId);
        }
    }

    /// <summary>Reports, from a substitute, the id that landed on its root element for the id it received.</summary>
    /// <param name="receivedId">The id the substitute received; nothing happens unless an item passed it.</param>
    /// <param name="landedId">The id the substitute renders on its root element.</param>
    public void Report(string? receivedId, string? landedId)
    {
        if (receivedId is not null && landedId is not null && items.TryGetValue(receivedId, out Action<string>? landed))
        {
            landed(landedId);
        }
    }
}
