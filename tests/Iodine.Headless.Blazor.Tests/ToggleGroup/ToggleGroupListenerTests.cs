// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The toggle group's listener list, which the toggles subscribe to one each (ADR 16, no O(n²) over items; the follow-up of the
/// item registries, 2026-12-02): adding and removing n listeners costs O(n) bookkeeping, and a notification runs the
/// listeners last-added first, over the listeners added before the pass began, whatever a listener subscribes or unsubscribes while it runs.
/// </summary>
public sealed class ToggleGroupListenerTests
{
    [Fact(DisplayName = "port: a toggle group adds and removes n listeners in time linear in n")]
    [Trait("Requirement", "TGG-STR-01")]
    public void Adds_and_removes_n_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(Create);

    [Fact(DisplayName = "port: a toggle group notifies its listeners last-added first")]
    [Trait("Requirement", "TGG-STR-01")]
    public void Notifies_its_listeners_in_order() => Assert.Equal("CBA", Create().Order());

    [Fact(DisplayName = "port: a toggle group listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "TGG-STR-01")]
    public void A_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("CBA|CA", Create().SelfRemoval());

    [Fact(DisplayName = "port: a toggle group listener subscribed while the toggle group notifies waits for the next change")]
    [Trait("Requirement", "TGG-STR-01")]
    public void A_listener_subscribed_during_a_notification() => Assert.Equal("CBA|DCBA", Create().AddDuringPass());

    [Fact(DisplayName = "port: a toggle group listener unsubscribed while the toggle group notifies, before its turn, is not notified")]
    [Trait("Requirement", "TGG-STR-01")]
    public void A_listener_unsubscribed_before_its_turn() => Assert.Equal("CB", Create().RemoveBeforeTurn());

    private static ListenerProbe Create()
    {
        ToggleGroupContext context = new([], (_, _, _) => Task.CompletedTask);
        bool disabled = false;
        return new ListenerProbe(context.AddListener, context.RemoveListener, () => context.SetState(context.Value, disabled = !disabled, false), () => context.ListenerSlots);
    }
}
