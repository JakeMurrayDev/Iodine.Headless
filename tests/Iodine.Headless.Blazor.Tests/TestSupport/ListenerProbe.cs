using System.Text;

namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// Drives one context's listener list for the listener titles (ADR 16, no O(n²) over items; the follow-up of the item
/// registries, 2026-12-02): the cost of adding and removing n listeners, counted by the context's own measure of the list
/// slots its bookkeeping touches rather than a wall time (the <c>StoreScalingTests</c> precedent), and what a listener that
/// subscribes or unsubscribes while it is being notified does to the pass.
/// </summary>
/// <param name="add">Adds a listener to the context.</param>
/// <param name="remove">Removes a listener from the context.</param>
/// <param name="notify">Changes the context's state, so that it notifies its listeners once.</param>
/// <param name="slots">Reads the context's count of the slots its listener bookkeeping touched.</param>
internal sealed class ListenerProbe(Action<Action> add, Action<Action> remove, Action notify, Func<long> slots)
{
    /// <summary>The smaller number of listeners each scaling title adds and removes.</summary>
    public const int Small = 2_000;

    /// <summary>The larger number, eight times the smaller.</summary>
    public const int Large = Small * 8;

    // A listener touches one slot as it is added and one as it is removed, and at most a few of the compactions and
    // re-indexing its removal takes part in. A scan per removal, as the lists had before, touches thousands of slots per
    // listener here.
    private const int SlotsPerListener = 10;

    /// <summary>Asserts that adding and removing n listeners, the last added first and the first added first, grows linearly with n.</summary>
    /// <param name="create">Creates a fresh context's probe.</param>
    public static void AssertLinear(Func<ListenerProbe> create)
    {
        long small = create().AddAndRemove(Small, lastFirst: true) + create().AddAndRemove(Small, lastFirst: false);
        long large = create().AddAndRemove(Large, lastFirst: true) + create().AddAndRemove(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerListener * Small, $"{Small} listeners touched {small} slots in the two orders, over {SlotsPerListener} per listener and order.");
        Assert.True(large <= 2L * SlotsPerListener * Large, $"{Large} listeners touched {large} slots in the two orders, over {SlotsPerListener} per listener and order.");
        Assert.True(large < small * 9, $"{Large} listeners touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    /// <summary>Adds three listeners, A, B and C in that order, and notifies once.</summary>
    /// <returns>The listeners in the order they ran, such as <c>CBA</c>.</returns>
    public string Order()
    {
        StringBuilder log = new();
        foreach (char name in "ABC")
        {
            add(Named(log, name));
        }

        notify();
        return log.ToString();
    }

    /// <summary>Adds A, B and C; B unsubscribes itself when it runs. Notifies twice.</summary>
    /// <returns>The two passes, separated by <c>|</c>, such as <c>CBA|CA</c>.</returns>
    public string SelfRemoval()
    {
        StringBuilder log = new();
        add(Named(log, 'A'));
        Action? b = null;
        b = () =>
        {
            log.Append('B');
            remove(b!);
        };
        add(b);
        add(Named(log, 'C'));

        notify();
        log.Append('|');
        notify();
        return log.ToString();
    }

    /// <summary>Adds A, B and C; the first listener to run subscribes D, once. Notifies twice.</summary>
    /// <returns>The two passes, separated by <c>|</c>, such as <c>CBA|DCBA</c>.</returns>
    public string AddDuringPass()
    {
        StringBuilder log = new();
        bool added = false;
        Action d = Named(log, 'D');
        foreach (char name in "ABC")
        {
            add(() =>
            {
                log.Append(name);
                if (!added)
                {
                    added = true;
                    add(d);
                }
            });
        }

        notify();
        log.Append('|');
        notify();
        return log.ToString();
    }

    /// <summary>Adds A, B and C; the first listener to run unsubscribes the one at the other end of the list. Notifies once.</summary>
    /// <returns>The listeners in the order they ran, such as <c>CB</c> when C removed A.</returns>
    public string RemoveBeforeTurn()
    {
        StringBuilder log = new();
        Action[] listeners = new Action[3];
        bool removed = false;
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            listeners[i] = () =>
            {
                log.Append((char)('A' + index));
                if (!removed)
                {
                    removed = true;
                    remove(listeners[2 - index]);
                }
            };
            add(listeners[i]);
        }

        notify();
        return log.ToString();
    }

    private static Action Named(StringBuilder log, char name) => () => log.Append(name);

    // Every listener is added, as a group's items mount, then removed; the last added first, as Blazor disposes a parent's
    // children, or the first, as a list that drops its leading items does. Each is its own delegate over its own target, as
    // each item part's is.
    private long AddAndRemove(int count, bool lastFirst)
    {
        Action[] listeners = new Action[count];
        for (int i = 0; i < count; i++)
        {
            int item = i;
            listeners[i] = () => GC.KeepAlive(item);
            add(listeners[i]);
        }

        for (int step = 0; step < count; step++)
        {
            remove(listeners[lastFirst ? count - 1 - step : step]);
        }

        return slots();
    }
}
