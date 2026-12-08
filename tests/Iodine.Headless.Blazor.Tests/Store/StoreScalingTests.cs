using Iodine.Headless.Blazor.Store;

namespace Iodine.Headless.Blazor.Tests.Store;

/// <summary>
/// The cost of subscribing and unsubscribing (the infrastructure audit's F13, 2026-12-01; ADR 16, no O(n²) over items).
/// Base UI's <c>Store</c> keeps its listeners in a <c>Set</c> (<c>store/Store.ts:46-51</c>), so mounting or unmounting n
/// parts costs O(n). The cost is the store's own count of the list slots its bookkeeping touches, not a wall time, so the
/// result does not depend on the machine (a timed ratio flaked once in three full L1 runs, 2026-12-01).
/// </summary>
public sealed class StoreScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // A part holds three entries (its selector subscription, that subscription's own listener and the part's listener),
    // each touching one slot as it is added, one as it is removed, and at most three of the compactions and re-indexing
    // its tombstone takes part in: 15 per part. The bound leaves room for a small store's scans before its index exists;
    // a scan per removal, as the lists had before the audit's F13, touches thousands of slots per part here.
    private const int SlotsPerPart = 20;

    [Fact(DisplayName = "port: mounting and unmounting n parts on one store grows linearly with n")]
    [Trait("Requirement", "UTL-STA-13")]
    public void Mounting_and_unmounting_n_parts_on_one_store_grows_linearly_with_n()
    {
        long small = MountAndUnmount(Small, lastFirst: true) + MountAndUnmount(Small, lastFirst: false);
        long large = MountAndUnmount(Large, lastFirst: true) + MountAndUnmount(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerPart * Small, $"{Small} parts touched {small} slots in the two orders, over {SlotsPerPart} per part and order.");
        Assert.True(large <= 2L * SlotsPerPart * Large, $"{Large} parts touched {large} slots in the two orders, over {SlotsPerPart} per part and order.");
        Assert.True(large < small * 9, $"{Large} parts touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // A guard of the Set order the base already kept, through the new tombstones and compaction (ADR 11 Amendments
    // 2026-11-19, a coverage title): red with a planted fault that inserts a listener at the front.
    [Fact(DisplayName = "port: subscriptions removed out of order, then re-added, keep Set order and notify once each")]
    [Trait("Requirement", "UTL-STA-13")]
    [Trait("Coverage", "audit-2026-12-01")]
    public void Subscriptions_removed_out_of_order_then_re_added_keep_set_order_and_notify_once_each()
    {
        Store<TestState> store = new(new TestState(0, "a"));
        List<int> order = [];
        Action<TestState>[] listeners = new Action<TestState>[40];
        IDisposable[] handles = new IDisposable[listeners.Length];
        for (int i = 0; i < listeners.Length; i++)
        {
            int index = i;
            listeners[i] = _ => order.Add(index);
            handles[i] = store.Subscribe(listeners[i]);
        }

        // Every even listener goes, from the back; then 4 and 10 come back, so they run last, in that order.
        for (int i = listeners.Length - 2; i >= 0; i -= 2)
        {
            handles[i].Dispose();
        }

        store.Subscribe(listeners[4]);
        store.Subscribe(listeners[10]);
        store.Subscribe(listeners[10]);
        store.Set(TestState.ValueField, 1);

        List<int> expected = [.. Enumerable.Range(0, listeners.Length).Where(i => i % 2 == 1), 4, 10];
        Assert.Equal(expected, order);

        // A handle disposed twice, or after its listener was removed through another handle, changes nothing more.
        handles[1].Dispose();
        handles[1].Dispose();
        order.Clear();
        store.Set(TestState.ValueField, 2);
        Assert.DoesNotContain(1, order);
        Assert.Equal(expected.Count - 1, order.Count);
    }

    // A part subscribes one selector subscription and one listener at mount and disposes both at unmount; the last mounted
    // unmounts first, as Blazor disposes a list's children, or the first, as a list that drops its leading items does.
    private static long MountAndUnmount(int parts, bool lastFirst)
    {
        Store<TestState> store = new(new TestState(0, "a"));
        SelectorSubscription<TestState>[] mounted = new SelectorSubscription<TestState>[parts];
        IDisposable[] listening = new IDisposable[parts];
        for (int i = 0; i < parts; i++)
        {
            mounted[i] = new SelectorSubscription<TestState>(store, static () => { });
            listening[i] = store.Subscribe(new Listener().OnChange);
        }

        for (int step = 0; step < parts; step++)
        {
            int i = lastFirst ? parts - 1 - step : step;
            listening[i].Dispose();
            mounted[i].Dispose();
        }

        return store.BookkeepingSlots;
    }

    // One delegate instance per part, as each part's own method is.
    private sealed class Listener
    {
        public void OnChange(TestState state)
        {
        }
    }
}
