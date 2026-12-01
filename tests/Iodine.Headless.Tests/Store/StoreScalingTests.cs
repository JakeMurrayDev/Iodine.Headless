using System.Diagnostics;
using Iodine.Headless.Store;

namespace Iodine.Headless.Tests.Store;

/// <summary>
/// The cost of subscribing and unsubscribing (the infrastructure audit's F13, 2026-12-01; ADR 16, no O(n²) over items).
/// Base UI's <c>Store</c> keeps its listeners in a <c>Set</c> (<c>store/Store.ts:46-51</c>), so mounting or unmounting n
/// parts costs O(n). The test compares two sizes eight times apart, so the machine's speed cancels out: linear work grows
/// about eight times, quadratic work about sixty-four times.
/// </summary>
public sealed class StoreScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    [Fact(DisplayName = "port: mounting and unmounting n parts on one store grows linearly with n")]
    [Trait("Requirement", "UTL-STA-13")]
    public void Mounting_and_unmounting_n_parts_on_one_store_grows_linearly_with_n()
    {
        MountAndUnmount(Small);
        double small = Fastest(Small);
        double large = Fastest(Large);

        double ratio = large / small;
        Assert.True(ratio < 24, $"{Large} parts took {ratio:F1} times as long as {Small} (linear is about 8, quadratic about 64).");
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

    private static double Fastest(int parts)
    {
        double best = double.MaxValue;
        for (int run = 0; run < 3; run++)
        {
            best = Math.Min(best, MountAndUnmount(parts));
        }

        return best;
    }

    // A part subscribes one selector subscription at mount and disposes it at unmount; the last mounted unmounts first,
    // as Blazor disposes a list's children.
    private static double MountAndUnmount(int parts)
    {
        Store<TestState> store = new(new TestState(0, "a"));
        SelectorSubscription<TestState>[] mounted = new SelectorSubscription<TestState>[parts];
        Stopwatch watch = Stopwatch.StartNew();
        for (int i = 0; i < parts; i++)
        {
            mounted[i] = new SelectorSubscription<TestState>(store, static () => { });
        }

        for (int i = parts - 1; i >= 0; i--)
        {
            mounted[i].Dispose();
        }

        return watch.Elapsed.TotalMilliseconds;
    }
}
