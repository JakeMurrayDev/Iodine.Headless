// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The direction provider's listener list, which every direction-reading component under the provider subscribes to (the
/// composite roots, the positioners, the sliders and scroll areas; ADR 16, no O(n²) over items; the follow-up of the
/// listener lists, 2026-12-03): adding and removing n listeners costs O(n) bookkeeping, and a change of direction runs the
/// listeners last-added first, over the listeners added before the pass began, whatever a listener subscribes or
/// unsubscribes while it runs (UTL-I18N-01).
/// </summary>
public sealed class DirectionProviderListenerTests
{
    [Fact(DisplayName = "port: a direction provider adds and removes n listeners in time linear in n")]
    [Trait("Requirement", "UTL-I18N-01")]
    public void Adds_and_removes_n_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(Create);

    [Fact(DisplayName = "port: a direction provider notifies its listeners last-added first")]
    [Trait("Requirement", "UTL-I18N-01")]
    public void Notifies_its_listeners_last_added_first() => Assert.Equal("CBA", Create().Order());

    [Fact(DisplayName = "port: a direction provider listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "UTL-I18N-01")]
    public void A_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("CBA|CA", Create().SelfRemoval());

    [Fact(DisplayName = "port: a direction provider listener subscribed while the provider notifies waits for the next change")]
    [Trait("Requirement", "UTL-I18N-01")]
    public void A_listener_subscribed_during_a_notification_waits() => Assert.Equal("CBA|DCBA", Create().AddDuringPass());

    [Fact(DisplayName = "port: a direction provider listener unsubscribed while the provider notifies, before its turn, is not notified")]
    [Trait("Requirement", "UTL-I18N-01")]
    public void A_listener_unsubscribed_before_its_turn_is_not_notified() => Assert.Equal("CB", Create().RemoveBeforeTurn());

    private static ListenerProbe Create()
    {
        DirectionProviderContext context = new();
        return new ListenerProbe(
            context.AddListener,
            context.RemoveListener,
            () => context.SetDirection(context.Direction == TextDirection.Ltr ? TextDirection.Rtl : TextDirection.Ltr),
            () => context.ListenerSlots);
    }
}
