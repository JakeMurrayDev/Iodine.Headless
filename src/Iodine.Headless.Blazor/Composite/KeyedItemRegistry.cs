using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Iodine.Headless.Blazor;

// CMP §4.2.2, CMP-STA-19..21, CMP-ALG-30 (internals/useItemRegistry.ts:14-54): M5 track 12's design point 3 (a), settled by
// the orchestrator 2026-11-11 (the Composite/ grant, new files only). Registrations go into the live map at once and ask the
// owner, once per batch (the latch), to publish; the owner calls Publish at its batch boundary, which copies the live map
// into a new snapshot that is never mutated after. Menu's filter is the consumer (MenuFilterEngine's items).
/// <summary>Represents a registry of items by key that publishes one immutable snapshot per render batch.</summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <typeparam name="TItem">The type of the items.</typeparam>
internal sealed class KeyedItemRegistry<TKey, TItem>
    where TKey : notnull
{
    private static readonly IReadOnlyDictionary<TKey, TItem> s_empty = new OrderedDictionary<TKey, TItem>();

    // ADR 16 (Menu's filter items, 2026-12-03): the live map was an OrderedDictionary, whose Remove moves every entry after
    // the removed one, so unmounting n items cost O(n²); Base UI's live map is a Map. The entries now keep their order in a
    // list whose removed entries are tombstones, compacted in order once they are at least half of it, and each key knows its
    // entry's slot, so a registration and a removal are O(1) amortized. The live values are a list rebuilt, in order, at the
    // first read after a removal or a replacement.
    private readonly List<Entry> entries = [];
    private readonly Dictionary<TKey, Held> live = [];
    private readonly List<TItem> liveValues = [];
    private readonly Action requestPublish;
    private bool publishRequested;
    private bool liveValuesStale;
    private int removed;
    private long registrySlots;

    /// <summary>Initializes a new instance of the <see cref="KeyedItemRegistry{TKey, TItem}"/> class.</summary>
    /// <param name="requestPublish">The callback that asks the owner to call <see cref="Publish"/> at its batch boundary; run at most once per batch.</param>
    public KeyedItemRegistry(Action requestPublish) => this.requestPublish = requestPublish ?? throw new ArgumentNullException(nameof(requestPublish));

    /// <summary>Gets the snapshot published at the latest batch boundary, in registration order.</summary>
    public IReadOnlyDictionary<TKey, TItem> Items { get; private set; } = s_empty;

    /// <summary>Gets the number of live registrations, including those whose snapshot has not been published yet.</summary>
    public int LiveCount => live.Count;

    /// <summary>Gets the live items in registration order, as a list an owner can index without a copy.</summary>
    /// <value>A list that a later registration or removal does not change until it is read again through this property.</value>
    public IReadOnlyList<TItem> LiveValues
    {
        get
        {
            if (liveValuesStale)
            {
                liveValuesStale = false;
                liveValues.Clear();
                registrySlots += entries.Count;
                foreach (Entry entry in entries)
                {
                    if (entry.Live)
                    {
                        liveValues.Add(entry.Item);
                    }
                }
            }

            return liveValues;
        }
    }

    // A deterministic measure of the registry's bookkeeping, which MenuFilterScalingTests reads instead of a wall time (the
    // StoreScalingTests precedent, ADR 05 Amendments 2026-12-01).
    /// <summary>Gets the number of entries the registry's bookkeeping has touched since it was created.</summary>
    /// <value>One per registration and removal, plus every entry a compaction or a rebuild of the live values passes over.</value>
    internal long RegistrySlots => registrySlots;

    /// <summary>Registers an item under a key, replacing the item a key already holds.</summary>
    /// <param name="key">The key.</param>
    /// <param name="item">The item.</param>
    /// <returns>The registration; disposing it removes the key unless a later registration holds it.</returns>
    public IDisposable Register(TKey key, TItem item)
    {
        Registration registration = new(this, key);
        registrySlots++;
        ref Held held = ref CollectionsMarshal.GetValueRefOrAddDefault(live, key, out bool exists);
        if (exists)
        {
            // The key keeps its place, as an ordered map's does.
            entries[held.Slot] = new Entry(key, item, Live: true);
            liveValuesStale = true;
        }
        else
        {
            held.Slot = entries.Count;
            entries.Add(new Entry(key, item, Live: true));
            if (!liveValuesStale)
            {
                liveValues.Add(item);
            }
        }

        held.Owner = registration;
        RequestPublish();
        return registration;
    }

    /// <summary>Publishes a new snapshot when a registration changed since the last one; the owner calls it at its batch boundary.</summary>
    /// <returns><see langword="true"/> when a new snapshot was published.</returns>
    public bool Publish()
    {
        if (!publishRequested)
        {
            return false;
        }

        publishRequested = false;
        if (live.Count == 0)
        {
            Items = s_empty;
            return true;
        }

        OrderedDictionary<TKey, TItem> snapshot = new(live.Count);
        foreach (Entry entry in entries)
        {
            if (entry.Live)
            {
                snapshot.Add(entry.Key, entry.Item);
            }
        }

        Items = snapshot;
        return true;
    }

    private void RequestPublish()
    {
        if (publishRequested)
        {
            return;
        }

        publishRequested = true;
        requestPublish();
    }

    private void Unregister(Registration registration)
    {
        // CMP-STA-20: a register -> unregister -> register sequence leaves the key with its latest registration.
        ref Held held = ref CollectionsMarshal.GetValueRefOrNullRef(live, registration.Key);
        if (Unsafe.IsNullRef(ref held) || !ReferenceEquals(held.Owner, registration))
        {
            return;
        }

        registrySlots++;
        entries[held.Slot] = default;
        live.Remove(registration.Key);
        removed++;
        liveValuesStale = true;
        CompactIfSparse();
        RequestPublish();
    }

    // The live entries keep their order; each key learns its entry's new slot.
    private void CompactIfSparse()
    {
        if (removed * 2 < entries.Count)
        {
            return;
        }

        registrySlots += entries.Count;
        int next = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            Entry entry = entries[i];
            if (entry.Live)
            {
                CollectionsMarshal.GetValueRefOrNullRef(live, entry.Key).Slot = next;
                entries[next++] = entry;
            }
        }

        entries.RemoveRange(next, entries.Count - next);
        removed = 0;
    }

    // A key's entry in registration order and the registration that holds the key.
    private struct Held
    {
        public int Slot;
        public Registration? Owner;
    }

    // A registered item, or a removed one's tombstone (the default, not live).
    private readonly record struct Entry(TKey Key, TItem Item, bool Live);

    private sealed class Registration(KeyedItemRegistry<TKey, TItem> registry, TKey key) : IDisposable
    {
        private bool disposed;

        public TKey Key { get; } = key;

        /// <inheritdoc />
        public void Dispose()
        {
            if (!disposed)
            {
                disposed = true;
                registry.Unregister(this);
            }
        }
    }
}
