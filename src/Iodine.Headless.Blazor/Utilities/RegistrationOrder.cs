namespace Iodine.Headless.Blazor.Utilities;

// ADR 16 (the item registries, 2026-12-02; the Select one was left open by the audit's fix phase of 2026-12-01): Base UI
// keeps registered items in a Map or a Set, whose insertion and deletion are O(1) and whose iteration is insertion order.
// The port's registries kept them in a List, whose Contains and Remove scan it, so mounting or unmounting n items cost
// O(n²). Each item now keeps its own slot, so a membership test and an addition are O(1). A removal leaves a null
// tombstone, and the slots are compacted, in order, once the tombstones are at least half of them and no pass is walking
// them, as the store's subscriptions are (ADR 05 Amendments 2026-12-01), so a removal is O(1) amortized. Nothing is
// allocated per item beyond the list's own growth. The registries of SEL-STA-05, CMP-STR-01 (the root's and the list's
// items), RDG-FOC-07, CKG-FOC-02, TAB-STA-04 and CMB-STR-09 hold their items in one.
/// <summary>Holds items in registration order, with constant-time membership and addition and amortized constant-time removal.</summary>
/// <typeparam name="T">The type of the items. An item keeps one slot, so it is held by at most one registration order at a time.</typeparam>
internal sealed class RegistrationOrder<T>
    where T : class, IRegistrationSlot
{
    private readonly List<T?> slots = [];
    private int removed;
    private int passes;
    private long touchedSlots;

    /// <summary>Gets the number of registered items.</summary>
    public int Count => slots.Count - removed;

    /// <summary>Gets the number of slots the bookkeeping has touched since the order was created.</summary>
    /// <value>
    /// One per membership test, per addition and per removal, plus every slot a compaction passes over; reading the items is
    /// not counted.
    /// </value>
    internal long TouchedSlots => touchedSlots;

    /// <summary>Returns an enumerator over the registered items in registration order.</summary>
    /// <returns>
    /// An enumerator that skips the items removed since the last compaction and reaches an item added during the pass; no
    /// compaction runs until it is disposed, so a removal during the pass moves no other item.
    /// </returns>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>Determines whether an item is registered.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when <paramref name="item"/> is registered here.</returns>
    public bool Contains(T item)
    {
        touchedSlots++;
        int slot = item.RegistrationSlot;
        return (uint)slot < (uint)slots.Count && ReferenceEquals(slots[slot], item);
    }

    /// <summary>Registers an item after the registered ones, unless it is registered already, when it keeps its place.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when <paramref name="item"/> was added.</returns>
    public bool Add(T item)
    {
        if (Contains(item))
        {
            return false;
        }

        touchedSlots++;
        item.RegistrationSlot = slots.Count;
        slots.Add(item);
        return true;
    }

    /// <summary>Removes a registered item; a later <see cref="Add"/> of it registers it last.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when <paramref name="item"/> was registered.</returns>
    public bool Remove(T item)
    {
        if (!Contains(item))
        {
            return false;
        }

        touchedSlots++;
        slots[item.RegistrationSlot] = null;
        item.RegistrationSlot = -1;
        removed++;
        CompactIfSparse();
        return true;
    }

    private void EndPass()
    {
        passes--;
        CompactIfSparse();
    }

    // The registered items keep their order, and each its new slot.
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
            if (slots[i] is { } item)
            {
                item.RegistrationSlot = next;
                slots[next++] = item;
            }
        }

        slots.RemoveRange(next, slots.Count - next);
        removed = 0;
    }

    /// <summary>Enumerates the registered items in registration order.</summary>
    public struct Enumerator : IDisposable
    {
        private readonly RegistrationOrder<T> order;
        private int slot;
        private T? current;
        private bool ended;

        /// <summary>Initializes a new instance of the <see cref="Enumerator"/> struct, which holds the order's compaction back until it is disposed.</summary>
        /// <param name="order">The order to enumerate.</param>
        internal Enumerator(RegistrationOrder<T> order)
        {
            this.order = order;
            slot = -1;
            current = null;
            ended = false;
            order.passes++;
        }

        /// <summary>Gets the current item.</summary>
        public readonly T Current => current!;

        /// <inheritdoc />
        public void Dispose()
        {
            if (!ended)
            {
                ended = true;
                order.EndPass();
            }
        }

        /// <summary>Moves to the next registered item.</summary>
        /// <returns><see langword="false"/> when no registered item follows.</returns>
        public bool MoveNext()
        {
            List<T?> slots = order.slots;
            while (++slot < slots.Count)
            {
                if (slots[slot] is { } item)
                {
                    current = item;
                    return true;
                }
            }

            current = null;
            return false;
        }
    }
}

/// <summary>An item that keeps its own slot in the <see cref="RegistrationOrder{T}"/> that holds it.</summary>
internal interface IRegistrationSlot
{
    /// <summary>Gets or sets the item's slot in the registration order that holds it.</summary>
    /// <value>The slot the order assigned, or -1 while no order holds the item.</value>
    int RegistrationSlot { get; set; }
}
