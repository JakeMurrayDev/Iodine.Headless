using System.Text;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The tabs root's two listener lists (ADR 16, no O(n²) over items; the follow-up of the item registries, 2026-12-02): the
/// tabs' listeners, which run in both passes of a change (TAB-STA-14), and the other parts' (the panels, the list, the
/// indicator and the root), one per tab and one per panel. Adding and removing n listeners costs O(n) bookkeeping, and each
/// pass runs the listeners last-added first, over the ones added before the pass began, whatever a listener subscribes or
/// unsubscribes while it runs.
/// </summary>
public sealed class TabsListenerTests
{
    [Fact(DisplayName = "port: a tabs root adds and removes n listeners in time linear in n")]
    [Trait("Requirement", "TAB-STA-14")]
    public void Adds_and_removes_n_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(CreateRootListeners);

    [Fact(DisplayName = "port: a tabs root adds and removes n tab listeners in time linear in n")]
    [Trait("Requirement", "TAB-STA-14")]
    public void Adds_and_removes_n_tab_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(CreateTabListeners);

    [Fact(DisplayName = "port: a tabs root notifies its listeners last-added first")]
    [Trait("Requirement", "TAB-STA-14")]
    public void Notifies_its_listeners_last_added_first() => Assert.Equal("CBA", CreateRootListeners().Order());

    [Fact(DisplayName = "port: a tabs root listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "TAB-STA-14")]
    public void A_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("CBA|CA", CreateRootListeners().SelfRemoval());

    [Fact(DisplayName = "port: a tabs root listener subscribed while the tabs root notifies waits for the next change")]
    [Trait("Requirement", "TAB-STA-14")]
    public void A_listener_subscribed_during_a_notification_waits() => Assert.Equal("CBA|DCBA", CreateRootListeners().AddDuringPass());

    [Fact(DisplayName = "port: a tabs root listener unsubscribed while the tabs root notifies, before its turn, is not notified")]
    [Trait("Requirement", "TAB-STA-14")]
    public void A_listener_unsubscribed_before_its_turn_is_not_notified() => Assert.Equal("CB", CreateRootListeners().RemoveBeforeTurn());

    // Each tab's listener runs in both passes, so every pass shows up twice in a log: the first pass, then the second.
    [Fact(DisplayName = "port: a tabs root notifies its tab listeners last-added first, in both passes, before its other listeners")]
    [Trait("Requirement", "TAB-STA-14")]
    public void Notifies_its_tab_listeners_in_both_passes_before_the_others()
    {
        TabsRootContext<int> context = NewContext();
        StringBuilder log = new();
        foreach (char name in "AB")
        {
            context.AddTabListener(first => log.Append(name).Append(first ? '1' : '2').Append(' '));
        }

        context.AddListener(() => log.Append("P "));
        context.SetOrientation(Orientation.Vertical);

        Assert.Equal("B1 A1 B2 A2 P ", log.ToString());
    }

    [Fact(DisplayName = "port: a tab listener that unsubscribes itself in the first pass leaves the others notified in both")]
    [Trait("Requirement", "TAB-STA-14")]
    public void A_tab_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("CBACA|CACA", CreateTabListeners().SelfRemoval());

    [Fact(DisplayName = "port: a tab listener subscribed in the first pass runs in the second")]
    [Trait("Requirement", "TAB-STA-14")]
    public void A_tab_listener_subscribed_in_the_first_pass_runs_in_the_second() => Assert.Equal("CBADCBA|DCBADCBA", CreateTabListeners().AddDuringPass());

    [Fact(DisplayName = "port: a tab listener unsubscribed in the first pass, before its turn, is notified in neither")]
    [Trait("Requirement", "TAB-STA-14")]
    public void A_tab_listener_unsubscribed_before_its_turn_is_notified_in_neither() => Assert.Equal("CBCB", CreateTabListeners().RemoveBeforeTurn());

    private static TabsRootContext<int> NewContext() => new(false, static (_, _) => Task.FromResult(true), static () => Task.CompletedTask);

    private static ListenerProbe CreateRootListeners()
    {
        TabsRootContext<int> context = NewContext();
        bool vertical = false;
        return new ListenerProbe(
            context.AddListener,
            context.RemoveListener,
            () => context.SetOrientation((vertical = !vertical) ? Orientation.Vertical : Orientation.Horizontal),
            () => context.ListenerSlots);
    }

    // A probe's listener runs as a tab's: once in each pass.
    private static ListenerProbe CreateTabListeners()
    {
        TabsRootContext<int> context = NewContext();
        Dictionary<Action, Action<bool>> tabListeners = new(ReferenceEqualityComparer.Instance);
        bool vertical = false;
        return new ListenerProbe(
            listener => context.AddTabListener(tabListeners[listener] = _ => listener()),
            listener => context.RemoveTabListener(tabListeners[listener]),
            () => context.SetOrientation((vertical = !vertical) ? Orientation.Vertical : Orientation.Horizontal),
            () => context.ListenerSlots);
    }
}
