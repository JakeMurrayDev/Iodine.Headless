namespace Iodine.Headless.Blazor;

// PSH-STA-33, PSH-EDGE-07; utils/popups/popupTriggerMap.ts. An insertion-ordered map from trigger id to the registered
// element. Base UI keeps its reverse index (element to id) only outside production; the port throws in every build
// (design point 6 of M4 track 1, settled by the orchestrator 2026-10-27 under ADR 02 Amendments 2026-10-20's always-on
// misuse errors; ADR 02 Amendments 2026-10-27), so the reverse index is always kept. Removing keeps the insertion order of
// the rest, as a JavaScript Map does.
// ADR 16 (audit 2026-12-01, popup-floating F4): a Map registers, finds and removes in constant time, so many detached
// triggers sharing one handle mount in linear time (popupTriggerMap.ts:1-8, 23-27). The registry of most popups holds a
// handful of triggers and scans them, allocating nothing more; past IndexThreshold it keeps an id index, and a removal
// leaves a hole in the list that a compaction closes once the holes outnumber the triggers, so every operation is constant
// time amortized.
/// <summary>Keeps the trigger elements registered with one popup store, by trigger id, in registration order.</summary>
internal sealed class PopupTriggerRegistry
{
    private const int IndexThreshold = 8;

    // A removed entry, while the index is kept, is a hole: its key is null.
    private readonly List<KeyValuePair<string, PopupTriggerElement>> entries = [];
    private readonly Dictionary<PopupTriggerElement, string> idsByElement = [];
    private readonly IEqualityComparer<string> idComparer;
    private Dictionary<string, int>? indexById;
    private int holes;

    /// <summary>Initializes a new instance of the <see cref="PopupTriggerRegistry"/> class, comparing ids ordinally.</summary>
    public PopupTriggerRegistry()
        : this(StringComparer.Ordinal)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PopupTriggerRegistry"/> class with the comparer of its ids.</summary>
    /// <param name="idComparer">The ordinal comparer of trigger ids, or a test's counting probe of one.</param>
    internal PopupTriggerRegistry(IEqualityComparer<string> idComparer)
    {
        this.idComparer = idComparer;
    }

    /// <summary>Gets the number of registered triggers.</summary>
    public int Count => entries.Count - holes;

    /// <summary>Gets the first registration in registration order.</summary>
    /// <exception cref="InvalidOperationException">No trigger is registered.</exception>
    public KeyValuePair<string, PopupTriggerElement> First
    {
        get
        {
            foreach (KeyValuePair<string, PopupTriggerElement> entry in entries)
            {
                if (entry.Key is not null)
                {
                    return entry;
                }
            }

            throw new InvalidOperationException("No trigger is registered.");
        }
    }

    // popupTriggerMap.ts:36-60.
    /// <summary>Registers <paramref name="element"/> under <paramref name="id"/>, replacing the element registered under that id.</summary>
    /// <param name="id">The trigger id.</param>
    /// <param name="element">The trigger element.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="element"/> is registered under another id.</exception>
    public void Add(string id, PopupTriggerElement element)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (idsByElement.TryGetValue(element, out string? existingId) && !string.Equals(existingId, id, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Iodine: A trigger element cannot be registered under multiple IDs in `PopupTriggerMap`.");
        }

        int index = IndexOf(id);
        if (index >= 0)
        {
            PopupTriggerElement previous = entries[index].Value;
            if (previous != element)
            {
                // Reusing an id for a different element evicts the previous one, which loses its claim on the id.
                idsByElement.Remove(previous);
            }

            entries[index] = new(id, element);
        }
        else
        {
            entries.Add(new(id, element));
            if (indexById is not null)
            {
                indexById[id] = entries.Count - 1;
            }
            else if (Count > IndexThreshold)
            {
                BuildIndex();
            }
        }

        idsByElement[element] = id;
    }

    /// <summary>Removes the element registered under <paramref name="id"/>.</summary>
    /// <param name="id">The trigger id.</param>
    public void Delete(string id)
    {
        int index = IndexOf(id);
        if (index < 0)
        {
            return;
        }

        idsByElement.Remove(entries[index].Value);
        if (indexById is null)
        {
            entries.RemoveAt(index);
            return;
        }

        indexById.Remove(id);
        entries[index] = default;
        holes++;
        if (holes > Count)
        {
            Compact();
        }
    }

    /// <summary>Gets the element registered under <paramref name="id"/>.</summary>
    /// <param name="id">The trigger id.</param>
    /// <param name="element">When this method returns, the element if one is registered; otherwise, the default value.</param>
    /// <returns><see langword="true"/> if an element is registered under <paramref name="id"/>; otherwise, <see langword="false"/>.</returns>
    public bool TryGetById(string? id, out PopupTriggerElement element)
    {
        int index = id is null ? -1 : IndexOf(id);
        element = index >= 0 ? entries[index].Value : default;
        return index >= 0;
    }

    /// <summary>Gets the element registered under <paramref name="id"/>, or <see langword="null"/>.</summary>
    /// <param name="id">The trigger id.</param>
    /// <returns>The element, or <see langword="null"/> when none is registered under <paramref name="id"/>.</returns>
    public PopupTriggerElement? GetById(string? id) => TryGetById(id, out PopupTriggerElement element) ? element : null;

    /// <summary>Gets the id <paramref name="element"/> is registered under.</summary>
    /// <param name="element">The element.</param>
    /// <param name="id">When this method returns, the id if the element is registered; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if it is registered under some id; otherwise, <see langword="false"/>.</returns>
    public bool TryGetId(PopupTriggerElement element, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? id) => idsByElement.TryGetValue(element, out id);

    /// <summary>Determines whether <paramref name="element"/> is registered.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> if it is registered under some id; otherwise, <see langword="false"/>.</returns>
    public bool HasElement(PopupTriggerElement element) => idsByElement.ContainsKey(element);

    /// <summary>Determines whether a registered element matches <paramref name="predicate"/>.</summary>
    /// <param name="predicate">The test.</param>
    /// <returns><see langword="true"/> if one does; otherwise, <see langword="false"/>.</returns>
    public bool HasMatchingElement(Func<PopupTriggerElement, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        foreach (KeyValuePair<string, PopupTriggerElement> entry in entries)
        {
            if (entry.Key is not null && predicate(entry.Value))
            {
                return true;
            }
        }

        return false;
    }

    private int IndexOf(string id)
    {
        if (indexById is not null)
        {
            return indexById.TryGetValue(id, out int found) ? found : -1;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Key is { } key && idComparer.Equals(key, id))
            {
                return i;
            }
        }

        return -1;
    }

    private void BuildIndex()
    {
        indexById = new Dictionary<string, int>(entries.Count * 2, idComparer);
        for (int i = 0; i < entries.Count; i++)
        {
            indexById[entries[i].Key] = i;
        }
    }

    // Closes the holes, keeping the order, and renumbers the index.
    private void Compact()
    {
        entries.RemoveAll(static entry => entry.Key is null);
        holes = 0;
        indexById!.Clear();
        for (int i = 0; i < entries.Count; i++)
        {
            indexById[entries[i].Key] = i;
        }
    }
}
