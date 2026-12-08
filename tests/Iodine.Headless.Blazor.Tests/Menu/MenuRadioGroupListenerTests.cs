// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The menu radio group's listener list, which the radio items subscribe to one each (ADR 16, no O(n²) over items; the follow-up of the
/// item registries, 2026-12-02): adding and removing n listeners costs O(n) bookkeeping, and a notification runs the
/// listeners in the order they were added, over a copy of the list taken when the pass began, whatever a listener subscribes or unsubscribes while it runs.
/// </summary>
public sealed class MenuRadioGroupListenerTests
{
    [Fact(DisplayName = "port: a menu radio group adds and removes n listeners in time linear in n")]
    [Trait("Requirement", "MNU-API-44")]
    public void Adds_and_removes_n_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(Create);

    [Fact(DisplayName = "port: a menu radio group notifies its listeners in the order they were added")]
    [Trait("Requirement", "MNU-API-44")]
    public void Notifies_its_listeners_in_order() => Assert.Equal("ABC", Create().Order());

    [Fact(DisplayName = "port: a menu radio group listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "MNU-API-44")]
    public void A_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("ABC|AC", Create().SelfRemoval());

    [Fact(DisplayName = "port: a menu radio group listener subscribed while the menu radio group notifies waits for the next change")]
    [Trait("Requirement", "MNU-API-44")]
    public void A_listener_subscribed_during_a_notification() => Assert.Equal("ABC|ABCD", Create().AddDuringPass());

    [Fact(DisplayName = "port: a menu radio group listener unsubscribed while the menu radio group notifies, before its turn, is still notified from the pass's copy")]
    [Trait("Requirement", "MNU-API-44")]
    public void A_listener_unsubscribed_before_its_turn() => Assert.Equal("ABC", Create().RemoveBeforeTurn());

    private static ListenerProbe Create()
    {
        MenuRadioGroupBehavior<int> group = new("Menu", static () => { });
        Dictionary<Action, IDisposable> subscriptions = new(ReferenceEqualityComparer.Instance);
        bool disabled = false;
        return new ListenerProbe(listener => subscriptions[listener] = group.GroupContext.Subscribe(listener), listener => subscriptions[listener].Dispose(), () => group.Apply(default, default, disabled = !disabled), () => group.ListenerSlots);
    }
}
