using Iodine.Headless.Blazor.Utilities;

namespace Iodine.Headless.Blazor;

// FLD-EDGE-13, FFI-EDGE-09 (one render per part per change). The field and fieldset scopes' subscriber list. Listeners run in
// registration order: an enclosing part registers in OnInitialized before the parts inside it, so it renders first, and a
// part its render re-renders (any part given a fragment) already shows the new state when its own listener runs, which then
// finds nothing to render. In reverse order every such part rendered twice: once from its listener, once from its parent.
/// <summary>The listeners of a field or fieldset scope, notified in registration order.</summary>
internal sealed class ChangeListeners
{
    private readonly ListenerList<Action> listeners = new();

    // A deterministic measure of the list's bookkeeping, which FieldsetListenerTests and FormListenerTests read instead of a
    // wall time (the StoreScalingTests precedent, ADR 05 Amendments 2026-12-01).
    /// <summary>Gets the number of list slots the bookkeeping has touched since the list was created.</summary>
    /// <value>One per listener added, looked up or removed, plus every slot a scan for a listener, a compaction or a re-indexing passes over.</value>
    internal long Slots => listeners.TouchedSlots;

    /// <summary>Adds a listener.</summary>
    /// <param name="listener">The listener.</param>
    public void Add(Action listener) => listeners.Add(listener);

    /// <summary>Removes a listener.</summary>
    /// <param name="listener">The listener.</param>
    public void Remove(Action listener) => listeners.Remove(listener);

    /// <summary>Removes every listener.</summary>
    public void Clear() => listeners.Clear();

    // ADR 16 (the listener lists, 2026-12-03): a removal leaves a tombstone, so the listener that ran keeps its slot and the
    // pass needs no search for it, which a removal during the pass made O(n) per listener.
    /// <summary>Runs every listener once, in registration order.</summary>
    /// <remarks>
    /// A listener may add or remove listeners (a part created or disposed by the render it triggers): an added listener
    /// runs too, and a removed one that has not run yet does not.
    /// </remarks>
    public void Notify()
    {
        foreach (Action listener in listeners.InOrder())
        {
            listener();
        }
    }
}
