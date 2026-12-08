using Iodine.Headless.Blazor.Interop;
using Iodine.Headless.Blazor.Utilities;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor;

// TAB §11 (TabsListContext); tabs/list/TabsListContext.ts. The List's registry of its Tabs by element id: the `tabs`
// module reports an activation, or a click or focus it did not activate, by the Tab's id (ADR 04 Amendments 2026-10-26;
// values never cross to JavaScript), and the List asks for the reports only while a Tab has a consumer handler (design
// point 5 of the Tabs track, settled by the orchestrator 2026-10-26). Cascaded fixed (ADR 16 rule 9).
/// <summary>The registry a tab list shares with the tabs and indicators rendered inside it.</summary>
internal sealed class TabsListContext
{
    private readonly RegistrationOrder<TabsTabEntry> tabs = new();
    private readonly Action handlersChanged;
    private Dictionary<string, TabsTabEntry>? byId;
    private long lookupSlots;

    /// <summary>Initializes a new instance of the <see cref="TabsListContext"/> class.</summary>
    /// <param name="handlersChanged">Called when a tab gained or lost a consumer click or focus handler.</param>
    public TabsListContext(Action handlersChanged)
    {
        this.handlersChanged = handlersChanged;
    }

    /// <summary>Gets a value indicating whether a tab of the list has a consumer <c>onclick</c>.</summary>
    /// <value><see langword="true"/> while at least one registered tab has one.</value>
    public bool AnyClickHandler
    {
        get
        {
            foreach (TabsTabEntry tab in tabs)
            {
                if (tab.HasConsumerClick)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets a value indicating whether a tab of the list has a consumer <c>onfocus</c>.</summary>
    /// <value><see langword="true"/> while at least one registered tab has one.</value>
    public bool AnyFocusHandler
    {
        get
        {
            foreach (TabsTabEntry tab in tabs)
            {
                if (tab.HasConsumerFocus)
                {
                    return true;
                }
            }

            return false;
        }
    }

    // A deterministic measure of the registry's bookkeeping, which TabsRegistryScalingTests reads instead of a wall time
    // (the StoreScalingTests precedent, ADR 05 Amendments 2026-12-01).
    /// <summary>Gets the number of list slots the tab registry's bookkeeping has touched since the context was created.</summary>
    /// <value>One per membership test, registration and removal, plus every slot a compaction passes over.</value>
    internal long RegistrySlots => tabs.TouchedSlots;

    // The same measure for the lookups by element id, which TabsReportScalingTests reads.
    /// <summary>Gets the number of registered tabs the lookups by element id have read since the context was created.</summary>
    /// <value>One per registered tab a lookup compares or a report's index reads, and one per reported item a report joins.</value>
    internal long LookupSlots => lookupSlots;

    /// <summary>Throws the error of a tab or indicator rendered outside a tab list.</summary>
    /// <param name="context">The cascaded context, or <see langword="null"/>.</param>
    /// <returns>The context.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static TabsListContext Require(TabsListContext? context)
    {
        // TAB-EDGE-02: thrown in every build (ADR 02 Amendments 2026-10-20), the RadioIndicator rewrite as precedent.
        return context ?? throw new InvalidOperationException(
            "Iodine: The `TabsList` context is missing. `TabsTab` and `TabsIndicator` must be placed within `<TabsList>`.");
    }

    /// <summary>Adds a tab to the registry.</summary>
    /// <param name="tab">The tab's entry.</param>
    public void Register(TabsTabEntry tab)
    {
        tabs.Add(tab);
        if (tab.HasConsumerClick || tab.HasConsumerFocus)
        {
            handlersChanged();
        }
    }

    /// <summary>Removes a tab from the registry.</summary>
    /// <param name="tab">The tab's entry.</param>
    public void Unregister(TabsTabEntry tab)
    {
        if (tabs.Remove(tab) && (tab.HasConsumerClick || tab.HasConsumerFocus))
        {
            handlersChanged();
        }
    }

    /// <summary>Records that a registered tab gained or lost a consumer click or focus handler.</summary>
    public void HandlersChanged() => handlersChanged();

    // TAB-STA-04, ADR 16 (the Tabs List's report, 2026-12-03): a report joined each reported item to its tab with a scan of
    // the registry, O(n²) per report; the registry is indexed by element id once per report, the first registered tab of an
    // id first, as the scan found it, and the index is emptied after, so it holds no disposed tab.
    /// <summary>Adds the tab of each reported item, in the report's order, to a list.</summary>
    /// <param name="items">The items the composite module reported, in document order.</param>
    /// <param name="found">The list that receives the tabs; an item whose id names no registered tab adds nothing.</param>
    public void FindAll(IReadOnlyList<CompositeItemBehavior> items, List<TabsTabEntry> found)
    {
        Dictionary<string, TabsTabEntry> index = byId ??= new(StringComparer.Ordinal);
        foreach (TabsTabEntry tab in tabs)
        {
            lookupSlots++;
            string id = tab.ElementId;
            if (id.Length > 0)
            {
                index.TryAdd(id, tab);
            }
        }

        for (int i = 0; i < items.Count; i++)
        {
            lookupSlots++;
            if (items[i].Registration.Id is { Length: > 0 } id && index.TryGetValue(id, out TabsTabEntry? tab))
            {
                found.Add(tab);
            }
        }

        index.Clear();
    }

    /// <summary>Finds the tab whose element has the given id.</summary>
    /// <param name="id">The element id, or <see langword="null"/>.</param>
    /// <returns>The tab's entry, or <see langword="null"/>.</returns>
    public TabsTabEntry? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        foreach (TabsTabEntry tab in tabs)
        {
            lookupSlots++;
            if (string.Equals(tab.ElementId, id, StringComparison.Ordinal))
            {
                return tab;
            }
        }

        return null;
    }

    /// <summary>Gets the fragment that cascades this context to <paramref name="content"/>.</summary>
    /// <param name="content">The content that receives the context.</param>
    /// <returns>The fragment.</returns>
    internal RenderFragment Cascade(RenderFragment? content) => builder =>
    {
        builder.OpenComponent<CascadingValue<TabsListContext>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<TabsListContext>.Value), this);
        builder.AddComponentParameter(2, nameof(CascadingValue<TabsListContext>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<TabsListContext>.ChildContent), content);
        builder.CloseComponent();
    };
}

// The List reaches a generic Tab through this entry: the activation the module reports names the Tab by its element id.
/// <summary>A tab as its list's registry sees it, independent of the type of its value.</summary>
internal abstract class TabsTabEntry : IRegistrationSlot
{
    /// <summary>Gets the id of the tab's element.</summary>
    /// <value>The consumer's id or the generated one.</value>
    public abstract string ElementId { get; }

    // TAB-STA-04, TAB-API-08: the registry's metadata (value, disabled, id) the Root reads in the List's order.
    /// <summary>Gets a value indicating whether the tab cannot be activated.</summary>
    /// <value>The tab's <c>Disabled</c> parameter.</value>
    public abstract bool Disabled { get; }

    /// <summary>Gets a value indicating whether the consumer gave the tab an <c>onclick</c>.</summary>
    /// <value><see langword="true"/> while the tab has one.</value>
    public abstract bool HasConsumerClick { get; }

    /// <summary>Gets a value indicating whether the consumer gave the tab an <c>onfocus</c>.</summary>
    /// <value><see langword="true"/> while the tab has one.</value>
    public abstract bool HasConsumerFocus { get; }

    /// <inheritdoc />
    public int RegistrationSlot { get; set; } = -1;

    /// <summary>Runs an activation inside the dispatch: the consumer's handler for the event, then the request.</summary>
    /// <param name="snapshot">The <c>click</c> or <c>focusin</c>.</param>
    /// <param name="direction">The direction the browser-side behavior measured.</param>
    /// <returns><see cref="DecisionPolicy.Stop"/> when the consumer's handler called <c>PreventPartHandler()</c>; otherwise <see cref="DecisionPolicy.Run"/>.</returns>
    public abstract DecisionPolicy DecideActivation(EventSnapshot snapshot, TabsActivationDirection direction);

    /// <summary>Runs an activation the browser-side behavior reported: the consumer's handler for the event, then the request.</summary>
    /// <param name="snapshot">The <c>click</c> or <c>focusin</c>.</param>
    /// <param name="direction">The direction the browser-side behavior measured.</param>
    /// <returns>A task that completes when the request has run.</returns>
    public abstract Task ActivateAsync(EventSnapshot snapshot, TabsActivationDirection direction);

    /// <summary>Runs the consumer's handler for a click or focus that activated nothing.</summary>
    /// <param name="snapshot">The <c>click</c> or <c>focusin</c>.</param>
    /// <returns>The consumer handler's task.</returns>
    public abstract Task RunConsumerHandlerAsync(EventSnapshot snapshot);
}

/// <summary>A tab as its root's registry sees it, with the value of the root's type.</summary>
/// <typeparam name="TValue">The type of the root's value.</typeparam>
internal abstract class TabsTabEntry<TValue> : TabsTabEntry
{
    /// <summary>Gets the tab's value.</summary>
    /// <value>The tab's <c>Value</c> parameter.</value>
    public abstract TValue Value { get; }

    // ADR 16 (the Tabs root's panel registry, 2026-12-03): the root's index of its tabs by value, which a panel's registration
    // notifies (TabsRootContext<TValue>.TrackTab); the tabs with one value are linked to each other.
    /// <summary>Gets or sets a value indicating whether the root's index of tabs by value holds the tab.</summary>
    /// <value><see langword="true"/> from the tab's first parameter set until it is disposed.</value>
    internal bool Tracked { get; set; }

    /// <summary>Gets or sets the value the root indexed the tab under.</summary>
    /// <value>The tab's value when it was last indexed.</value>
    internal TValue TrackedValue { get; set; } = default!;

    /// <summary>Gets or sets the tab indexed under the same value before this one.</summary>
    /// <value>The tab, or <see langword="null"/> when this one heads the value's tabs.</value>
    internal TabsTabEntry<TValue>? PreviousWithValue { get; set; }

    /// <summary>Gets or sets the tab indexed under the same value after this one.</summary>
    /// <value>The tab, or <see langword="null"/> when this one is the value's last.</value>
    internal TabsTabEntry<TValue>? NextWithValue { get; set; }

    // TAB-ARIA-05: the tab's aria-controls names the panel registered for its value.
    /// <summary>Runs the tab's listener after the registration of the panel for its value changed.</summary>
    public abstract void PanelChanged();
}
