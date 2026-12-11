namespace Iodine.Headless.Blazor.Store;

// UTL §4.2.1; ADR 05 §1; UTL-ALG-03
/// <summary>
/// Represents an observable state container (Base UI's <c>Store</c>): one immutable record and an ordered set of listeners
/// that are notified synchronously after every write.
/// </summary>
/// <typeparam name="TState">The type of the immutable state record.</typeparam>
/// <remarks>
/// <para>
/// Every write replaces the record, which is readable synchronously through <see cref="State"/>. Listeners run in
/// subscription order. Before any of them runs, every <see cref="SelectorSubscription{TState}"/> of the store re-evaluates
/// its selections for the new record, so a listener that renders synchronously reads every part's selections for that
/// record. A listener that writes during a pass starts a nested pass that notifies every listener with the newer record,
/// and the outer pass stops, so no listener receives a stale record. Equality is <see cref="Equality.Is{T}(T, T)"/>.
/// </para>
/// <para>
/// A store does not marshal between threads: write to it on the renderer's synchronization context (part handlers,
/// lifecycle methods, interop callbacks), so that listeners that render run there too. A timer callback goes through
/// <see cref="Microsoft.AspNetCore.Components.ComponentBase.InvokeAsync(System.Action)"/> first.
/// </para>
/// </remarks>
public class Store<TState>
    where TState : class, IStoreState<TState>
{
    // The infrastructure audit's F13 (2026-12-01): a store with this many listeners finds one through a dictionary instead
    // of a scan, so subscribing and unsubscribing stay O(1) as Base UI's Set does; a smaller store allocates nothing more.
    private const int IndexThreshold = 16;

    // Insertion-ordered and iterated live (UTL §8.2): a removed listener becomes a null tombstone, so a pass skips it, and
    // one added during a pass is appended and reached. Tombstones are compacted when no pass runs and they are at least
    // half the list, so a removal costs O(1) amortized (audit F13).
    private List<object?>? listeners;

    // Issue 417 (design point 10-142b (c), chosen by the user 2026-11-28; ADR 05 Amendments 2026-11-28): the selector
    // subscriptions, refreshed for a new record before any listener runs; tombstoned and compacted as the listeners are,
    // each knowing its own index (SelectorSubscription.StoreIndex).
    private List<SelectorSubscription<TState>?>? subscriptions;
    private Dictionary<Action<TState>, int>? listenerIndex;
    private TState state;
    private int updateTick;
    private int notifyDepth;
    private int listenerTombstones;
    private int subscriptionTombstones;
    private int delegateListenerCount;
    private long bookkeepingSlots;

    // UTL-STA-14
    /// <summary>
    /// Initializes a new instance of the <see cref="Store{TState}"/> class that holds <paramref name="state"/> and has no listeners.
    /// </summary>
    /// <param name="state">The initial record.</param>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is <see langword="null"/>.</exception>
    public Store(TState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.state = state;
    }

    // UTL-STA-07
    /// <summary>
    /// Gets the current record.
    /// </summary>
    /// <value>The record written last. It is replaced on every write and is never mutated; write through the store instead.</value>
    public TState State => state;

    // The infrastructure audit's F13: a deterministic measure of the subscription bookkeeping, which StoreScalingTests reads
    // instead of a wall time.
    /// <summary>Gets the number of list slots the subscription bookkeeping has touched since the store was created.</summary>
    /// <value>
    /// One per selector subscription added or removed and per listener looked up through the index, plus every slot a scan
    /// for a listener, a compaction or a re-index passes over; the notification passes are not counted.
    /// </value>
    internal long BookkeepingSlots => bookkeepingSlots;

    // UTL-STA-13
    /// <summary>
    /// Registers a listener that runs after every write with the new record.
    /// </summary>
    /// <param name="listener">The listener to call with each new record.</param>
    /// <returns>An object whose <see cref="IDisposable.Dispose"/> unregisters <paramref name="listener"/>, even during a notification pass.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="listener"/> is <see langword="null"/>.</exception>
    /// <remarks>Registering the same delegate instance twice has no further effect.</remarks>
    public IDisposable Subscribe(Action<TState> listener)
    {
        ArgumentNullException.ThrowIfNull(listener);
        if (IndexOf(listener) < 0)
        {
            listeners ??= [];
            listenerIndex?.Add(listener, listeners.Count);
            listeners.Add(listener);
            delegateListenerCount++;
            if (listenerIndex is null && delegateListenerCount >= IndexThreshold)
            {
                IndexListeners();
            }
        }

        return new Subscription(this, listener);
    }

    // UTL-STA-08, UTL-ALG-03
    /// <summary>
    /// Replaces the record with <paramref name="next"/> and calls every listener with it, in subscription order.
    /// </summary>
    /// <param name="next">The new record.</param>
    /// <exception cref="ArgumentNullException"><paramref name="next"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Nothing happens when <paramref name="next"/> is the current record (the same reference). Every selector subscription
    /// re-evaluates its selections first, then the listeners run. When a listener writes during the pass, that nested write
    /// notifies every listener with the newer record and the outer pass stops, so the listeners it had not reached never see
    /// the stale record.
    /// </remarks>
    public void SetState(TState next)
    {
        ArgumentNullException.ThrowIfNull(next);
        if (ReferenceEquals(state, next))
        {
            return;
        }

        state = next;
        int tick = ++updateTick;
        notifyDepth++;
        try
        {
            // Issue 417: React renders a commit's parts in one batch, each reading its snapshot of the committed record
            // (UTL-STA-26); here a listener can render outside a batch at once, and the parts it re-renders read their
            // selections, so all of them are refreshed before the first listener runs. Selectors do not write.
            if (subscriptions is not null)
            {
                for (int i = 0; i < subscriptions.Count; i++)
                {
                    subscriptions[i]?.Refresh(next);
                }
            }

            if (listeners is not null)
            {
                for (int i = 0; i < listeners.Count; i++)
                {
                    if (tick != updateTick)
                    {
                        // A listener wrote again: that nested pass has already notified everyone with the newer record.
                        return;
                    }

                    object? entry = listeners[i];
                    if (entry is SelectorSubscription<TState> selectorSubscription)
                    {
                        selectorSubscription.NotifyIfChanged();
                    }
                    else if (entry is Action<TState> action)
                    {
                        action(next);
                    }
                }
            }
        }
        finally
        {
            notifyDepth--;
            CompactIfSparse();
        }
    }

    // UTL-STA-11; ADR 05 §1
    /// <summary>
    /// Writes the record that <paramref name="change"/> returns for the current one, with one notification.
    /// </summary>
    /// <param name="change">A function from the current record to the new one, typically <c>state =&gt; state with { … }</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is <see langword="null"/>.</exception>
    /// <remarks>Nothing happens when every member of the result equals the current one by <see cref="Equality.Is{T}(T, T)"/>.</remarks>
    public void Update(Func<TState, TState> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Write(change(state));
    }

    // UTL-STA-11
    /// <summary>
    /// Writes the record that <paramref name="change"/> returns for the current one and <paramref name="arg"/>, with one notification.
    /// </summary>
    /// <typeparam name="TArg">The type of the value passed to <paramref name="change"/>.</typeparam>
    /// <param name="change">A function from the current record and <paramref name="arg"/> to the new record.</param>
    /// <param name="arg">The value passed to <paramref name="change"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Nothing happens when every member of the result equals the current one by <see cref="Equality.Is{T}(T, T)"/>. Passing
    /// the values as <paramref name="arg"/> lets <paramref name="change"/> be a static lambda that allocates no closure.
    /// </remarks>
    public void Update<TArg>(Func<TState, TArg, TState> change, TArg arg)
    {
        ArgumentNullException.ThrowIfNull(change);
        Write(change(state, arg));
    }

    // UTL-STA-10
    /// <summary>
    /// Writes one member of the record.
    /// </summary>
    /// <typeparam name="TValue">The type of the member.</typeparam>
    /// <param name="field">The key of the member to write.</param>
    /// <param name="value">The new value of the member.</param>
    /// <exception cref="ArgumentNullException"><paramref name="field"/> is <see langword="null"/>.</exception>
    /// <remarks>Nothing happens when the member already equals <paramref name="value"/> by <see cref="Equality.Is{T}(T, T)"/>.</remarks>
    public void Set<TValue>(StoreField<TState, TValue> field, TValue value)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!Equality.Is(field.Get(state), value))
        {
            SetState(field.With(state, value));
        }
    }

    // UTL-STA-12
    /// <summary>
    /// Replaces the record with a copy that holds the same values and notifies every listener.
    /// </summary>
    /// <remarks>Use it to re-broadcast when an object the record holds, such as a nested store, has changed.</remarks>
    public void NotifyAll()
    {
        SetState(TState.Copy(state));
    }

    // UTL-STA-17
    /// <summary>
    /// Evaluates a selector against the current record without subscribing.
    /// </summary>
    /// <typeparam name="TValue">The type of the selected value.</typeparam>
    /// <param name="selector">The selector, typically a <c>static readonly</c> field of the store.</param>
    /// <returns>The result of <paramref name="selector"/> for <see cref="State"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="selector"/> is <see langword="null"/>.</exception>
    public TValue Select<TValue>(Func<TState, TValue> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return selector(state);
    }

    // UTL-STA-17
    /// <summary>
    /// Evaluates a selector that takes an argument against the current record without subscribing.
    /// </summary>
    /// <typeparam name="TArg">The type of the selector's argument.</typeparam>
    /// <typeparam name="TValue">The type of the selected value.</typeparam>
    /// <param name="selector">The selector, typically a <c>static readonly</c> field of the store.</param>
    /// <param name="arg">The argument passed to <paramref name="selector"/>.</param>
    /// <returns>The result of <paramref name="selector"/> for <see cref="State"/> and <paramref name="arg"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="selector"/> is <see langword="null"/>.</exception>
    public TValue Select<TArg, TValue>(Func<TState, TArg, TValue> selector, TArg arg)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return selector(state, arg);
    }

    // UTL-STA-24
    /// <summary>
    /// Calls a listener with the current selection now and again whenever the selection changes.
    /// </summary>
    /// <typeparam name="TValue">The type of the selected value.</typeparam>
    /// <param name="selector">The selector to observe.</param>
    /// <param name="listener">The listener, called with the new value, the previous value and this store.</param>
    /// <returns>An object whose <see cref="IDisposable.Dispose"/> stops the observation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="selector"/> or <paramref name="listener"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <paramref name="listener"/> runs immediately with <c>(current, current, store)</c>, then after every notification whose
    /// selection differs from the previous one by <see cref="Equality.Is{T}(T, T)"/>, with <c>(new, previous, store)</c>.
    /// </remarks>
    public IDisposable Observe<TValue>(Func<TState, TValue> selector, Action<TValue, TValue, Store<TState>> listener)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(listener);
        TValue previous = selector(state);
        listener(previous, previous, this);
        return Subscribe(next =>
        {
            TValue value = selector(next);
            if (!Equality.Is(previous, value))
            {
                TValue old = previous;
                previous = value;
                listener(value, old, this);
            }
        });
    }

    /// <summary>Adds a selector subscription to the ones refreshed before the listeners of each write.</summary>
    /// <param name="subscription">The subscription.</param>
    internal void AddSubscription(SelectorSubscription<TState> subscription)
    {
        subscriptions ??= [];
        listeners ??= [];
        bookkeepingSlots += 2;
        subscription.StoreIndex = subscriptions.Count;
        subscriptions.Add(subscription);
        subscription.ListenerIndex = listeners.Count;
        listeners.Add(subscription);
    }

    /// <summary>Removes a selector subscription from the ones refreshed before the listeners, even during a pass.</summary>
    /// <param name="subscription">The subscription.</param>
    internal void RemoveSubscription(SelectorSubscription<TState> subscription)
    {
        bookkeepingSlots++;
        int index = subscription.StoreIndex;
        if (subscriptions is null || index < 0 || index >= subscriptions.Count || !ReferenceEquals(subscriptions[index], subscription))
        {
            return;
        }

        subscriptions[index] = null;
        subscription.StoreIndex = -1;
        subscriptionTombstones++;

        int listenerIdx = subscription.ListenerIndex;
        if (listeners is not null && listenerIdx >= 0 && listenerIdx < listeners.Count && ReferenceEquals(listeners[listenerIdx], subscription))
        {
            bookkeepingSlots++;
            listeners[listenerIdx] = null;
            subscription.ListenerIndex = -1;
            listenerTombstones++;
        }

        CompactIfSparse();
    }

    // Review item 2 (ADR 05 Amendments 2026-12-01): a store a component that is not a part created (a popup root) routes the
    // failures of its consumer callbacks' rests through the earliest part that reads it and is still mounted.
    /// <summary>Finds the earliest live selector subscription whose owner is a part.</summary>
    /// <returns>That part, or <see langword="null"/> when no part reads the store.</returns>
    internal IConsumerTaskOwner? FindSubscriberOwner()
    {
        if (subscriptions is null)
        {
            return null;
        }

        for (int i = 0; i < subscriptions.Count; i++)
        {
            if (subscriptions[i]?.Owner is { } owner)
            {
                return owner;
            }
        }

        return null;
    }

    private void Write(TState next)
    {
        if (!ReferenceEquals(next, state) && !TState.ShallowEquals(state, next))
        {
            SetState(next);
        }
    }

    private int IndexOf(Action<TState> listener)
    {
        if (listeners is null)
        {
            return -1;
        }

        if (listenerIndex is not null)
        {
            bookkeepingSlots++;
            return listenerIndex.TryGetValue(listener, out int indexed) ? indexed : -1;
        }

        if (delegateListenerCount == 0)
        {
            return -1;
        }

        for (int i = 0; i < listeners.Count; i++)
        {
            if (ReferenceEquals(listeners[i], listener))
            {
                bookkeepingSlots += i + 1;
                return i;
            }
        }

        bookkeepingSlots += listeners.Count;
        return -1;
    }

    private void Unsubscribe(Action<TState> listener)
    {
        int index = IndexOf(listener);
        if (index < 0)
        {
            return;
        }

        listeners![index] = null;
        listenerIndex?.Remove(listener);
        delegateListenerCount--;
        listenerTombstones++;
        CompactIfSparse();
    }

    // Base UI's Set keeps the order of the listeners that remain, and so does this compaction.
    private void CompactIfSparse()
    {
        if (notifyDepth > 0)
        {
            return;
        }

        if (listeners is not null && listenerTombstones > 0 && listenerTombstones * 2 >= listeners.Count)
        {
            bookkeepingSlots += listeners.Count;
            listeners.RemoveAll(static listener => listener is null);
            listenerTombstones = 0;
            for (int i = 0; i < listeners.Count; i++)
            {
                if (listeners[i] is SelectorSubscription<TState> sub)
                {
                    sub.ListenerIndex = i;
                }
            }

            if (listenerIndex is not null)
            {
                IndexListeners();
            }
        }

        if (subscriptions is not null && subscriptionTombstones > 0 && subscriptionTombstones * 2 >= subscriptions.Count)
        {
            bookkeepingSlots += subscriptions.Count;
            subscriptions.RemoveAll(static subscription => subscription is null);
            subscriptionTombstones = 0;
            bookkeepingSlots += subscriptions.Count;
            for (int i = 0; i < subscriptions.Count; i++)
            {
                subscriptions[i]!.StoreIndex = i;
            }
        }
    }

    private void IndexListeners()
    {
        if (listeners is null)
        {
            return;
        }

        if (listenerIndex is null)
        {
            listenerIndex = new Dictionary<Action<TState>, int>(delegateListenerCount * 2, ReferenceEqualityComparer.Instance);
        }
        else
        {
            listenerIndex.Clear();
        }

        bookkeepingSlots += listeners.Count;
        for (int i = 0; i < listeners.Count; i++)
        {
            if (listeners[i] is Action<TState> listener)
            {
                listenerIndex[listener] = i;
            }
        }
    }

    private sealed class Subscription(Store<TState> store, Action<TState> listener) : IDisposable
    {
        /// <inheritdoc />
        public void Dispose() => store.Unsubscribe(listener);
    }
}
