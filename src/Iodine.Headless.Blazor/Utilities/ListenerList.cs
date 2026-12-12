using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Iodine.Headless.Blazor.Utilities;

// ADR 16 (the listener lists, 2026-12-03; the follow-up of the item registries of 2026-12-02): a context that one part per
// item subscribes to (a radio group's radios, a toolbar's buttons, a form's fields, a tooltip provider's triggers, ...)
// kept its listeners in a List, whose Remove scans it and moves the listeners after the removed one, so mounting or
// unmounting n items cost O(n²); Base UI's listeners are a Set or React's own subscriptions. The list's sibling,
// RegistrationOrder, needs each item to keep its slot, which a delegate cannot, so a listener is found as the store's
// listeners are (ADR 05 Amendments 2026-12-01): by a scan while the list is short and through an index once it holds
// IndexThreshold, so a short list allocates nothing more. A removal leaves a null tombstone, and the slots are compacted,
// in order, once the tombstones are at least half of them and no pass is walking them, so a removal is O(1) amortized.
// Listeners compare as a List compared them, by delegate equality, and a listener added twice is held twice, the first
// removed first. A pass walks the slots it began with: in order, reaching a listener added during it, or in reverse,
// from the last listener added before it began; either skips a listener removed before its turn.
/// <summary>Holds a context's listeners in the order they were added, with amortized constant-time addition and removal.</summary>
/// <typeparam name="TListener">The type of the listeners.</typeparam>
internal sealed class ListenerList<TListener>
    where TListener : class
{
    // The store's threshold (Store<TState>.IndexThreshold): below it a scan is as cheap as a lookup.
    private const int IndexThreshold = 16;

    private readonly List<TListener?> slots = [];
    private Dictionary<TListener, IndexEntry>? index;
    private int removed;
    private int passes;
    private long touchedSlots;

    /// <summary>Gets the number of listeners.</summary>
    public int Count => slots.Count - removed;

    /// <summary>Gets the number of slots the bookkeeping has touched since the list was created.</summary>
    /// <value>
    /// One per listener added, looked up through the index or removed, plus every slot a scan for a listener, a compaction or a
    /// re-indexing passes over; the passes are not counted.
    /// </value>
    internal long TouchedSlots => touchedSlots;

    /// <summary>Adds a listener after the others.</summary>
    /// <param name="listener">The listener.</param>
    public void Add(TListener listener)
    {
        touchedSlots++;
        int slot = slots.Count;
        slots.Add(listener);
        if (index is not null)
        {
            Index(listener, slot);
        }
        else if (Count >= IndexThreshold)
        {
            BuildIndex();
        }
    }

    /// <summary>Removes the first listener equal to <paramref name="listener"/>.</summary>
    /// <param name="listener">The listener.</param>
    /// <returns><see langword="true"/> when the list held the listener.</returns>
    public bool Remove(TListener listener)
    {
        int slot = IndexOf(listener);
        if (slot < 0)
        {
            return false;
        }

        touchedSlots++;
        slots[slot] = null;
        removed++;
        if (index is not null)
        {
            Unindex(listener, slot);
        }

        CompactIfSparse();
        return true;
    }

    /// <summary>Removes every listener; a pass that is walking the list reaches none of them.</summary>
    public void Clear()
    {
        touchedSlots += slots.Count;
        index?.Clear();
        if (passes > 0)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i] = null;
            }

            removed = slots.Count;
            return;
        }

        slots.Clear();
        removed = 0;
    }

    /// <summary>Returns a pass over the listeners in the order they were added.</summary>
    /// <returns>A pass that reaches a listener added during it and skips one removed before its turn.</returns>
    public Pass InOrder() => new(this, reverse: false);

    /// <summary>Returns a pass over the listeners added before it began, the last added first.</summary>
    /// <returns>A pass that does not reach a listener added during it and skips one removed before its turn.</returns>
    public Pass InReverse() => new(this, reverse: true);

    /// <summary>Copies the listeners, in the order they were added, into a new array.</summary>
    /// <returns>The listeners now held; removing one later leaves the copy as it is.</returns>
    public TListener[] ToArray()
    {
        TListener[] copy = new TListener[Count];
        int next = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } listener)
            {
                copy[next++] = listener;
            }
        }

        return copy;
    }

    private void EndPass()
    {
        passes--;
        CompactIfSparse();
    }

    private int IndexOf(TListener listener)
    {
        if (index is not null)
        {
            touchedSlots++;
            return index.TryGetValue(listener, out IndexEntry entry) ? entry.Slot : -1;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            touchedSlots++;
            if (slots[i] is { } held && held.Equals(listener))
            {
                return i;
            }
        }

        return -1;
    }

    // The index holds a listener's first slot; a listener held more than once counts its later slots, which only a removal
    // of the first scans for.
    private void Index(TListener listener, int slot)
    {
        ref IndexEntry entry = ref CollectionsMarshal.GetValueRefOrAddDefault(index!, listener, out bool exists);
        if (exists)
        {
            entry.Later++;
        }
        else
        {
            entry = new IndexEntry(slot, 0);
        }
    }

    private void Unindex(TListener listener, int slot)
    {
        ref IndexEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(index!, listener);
        if (entry.Later == 0)
        {
            index!.Remove(listener);
            return;
        }

        for (int i = slot + 1; i < slots.Count; i++)
        {
            touchedSlots++;
            if (slots[i] is { } held && held.Equals(listener))
            {
                entry = new IndexEntry(i, entry.Later - 1);
                return;
            }
        }
    }

    private void BuildIndex()
    {
        if (index is null)
        {
            index = new Dictionary<TListener, IndexEntry>(Count * 2, ListenerComparer.Instance);
        }
        else
        {
            index.Clear();
        }

        touchedSlots += slots.Count;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } listener)
            {
                Index(listener, i);
            }
        }
    }

    // The listeners keep their order; the index learns their new slots.
    private void CompactIfSparse()
    {
        if (passes > 0 || removed == 0 || removed * 2 < slots.Count)
        {
            return;
        }

        touchedSlots += slots.Count;
        int next = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } listener)
            {
                slots[next++] = listener;
            }
        }

        slots.RemoveRange(next, slots.Count - next);
        removed = 0;
        if (index is not null)
        {
            BuildIndex();
        }
    }

    /// <summary>Walks the listeners; the list compacts nothing until the pass is disposed, so a removal during it moves no listener.</summary>
    public struct Pass : IDisposable
    {
        private readonly ListenerList<TListener> list;
        private readonly bool reverse;
        private int slot;
        private TListener? current;
        private bool ended;

        /// <summary>Initializes a new instance of the <see cref="Pass"/> struct, which holds the list's compaction back until it is disposed.</summary>
        /// <param name="list">The list to walk.</param>
        /// <param name="reverse">Whether to walk from the last listener added before the pass began.</param>
        internal Pass(ListenerList<TListener> list, bool reverse)
        {
            this.list = list;
            this.reverse = reverse;
            slot = reverse ? list.slots.Count : -1;
            current = null;
            ended = false;
            list.passes++;
        }

        /// <summary>Gets the current listener.</summary>
        public readonly TListener Current => current!;

        /// <inheritdoc />
        public void Dispose()
        {
            if (!ended)
            {
                ended = true;
                list.EndPass();
            }
        }

        /// <summary>Returns the pass itself, so that <see langword="foreach"/> walks it.</summary>
        /// <returns>This pass.</returns>
        public readonly Pass GetEnumerator() => this;

        /// <summary>Moves to the next listener.</summary>
        /// <returns><see langword="false"/> when no listener follows.</returns>
        public bool MoveNext()
        {
            List<TListener?> slots = list.slots;
            if (reverse)
            {
                while (--slot >= 0)
                {
                    if (slot < slots.Count && slots[slot] is { } listener)
                    {
                        current = listener;
                        return true;
                    }
                }
            }
            else
            {
                while (++slot < slots.Count)
                {
                    if (slots[slot] is { } listener)
                    {
                        current = listener;
                        return true;
                    }
                }
            }

            current = null;
            return false;
        }
    }

    // A listener's first slot, and how many more slots hold an equal listener.
    private record struct IndexEntry(int Slot, int Later);

    // Delegate equality, as List<T>.Remove compares; equal delegates share their target, so its identity is the hash, which
    // reads no method and allocates nothing on either runtime.
    private sealed class ListenerComparer : IEqualityComparer<TListener>
    {
        public static readonly ListenerComparer Instance = new();

        /// <inheritdoc />
        public bool Equals(TListener? x, TListener? y) => x is null ? y is null : x.Equals(y);

        /// <inheritdoc />
        public int GetHashCode(TListener obj) => obj is Delegate del
            ? (del.Target is { } target ? RuntimeHelpers.GetHashCode(target) : del.GetType().GetHashCode())
            : RuntimeHelpers.GetHashCode(obj);
    }
}
