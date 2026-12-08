using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// A navigation menu root's target listeners, which each Item's Content subscribes to (ADR 16, no O(n²) over items; the
/// follow-up of the listener lists, 2026-12-03): adding and removing n listeners costs O(n) bookkeeping, and a change of the
/// viewport target runs the listeners last-added first, over the listeners added before the pass began, whatever a listener
/// subscribes or unsubscribes while it runs (NAV-STA-08).
/// </summary>
public sealed class NavigationMenuTargetListenerTests
{
    [Fact(DisplayName = "port: a navigation menu root adds and removes n target listeners in time linear in n")]
    [Trait("Requirement", "NAV-STA-08")]
    public void Adds_and_removes_n_target_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(Create);

    [Fact(DisplayName = "port: a navigation menu root notifies its target listeners last-added first")]
    [Trait("Requirement", "NAV-STA-08")]
    public void Notifies_its_target_listeners_last_added_first() => Assert.Equal("CBA", Create().Order());

    [Fact(DisplayName = "port: a navigation menu target listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "NAV-STA-08")]
    public void A_target_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("CBA|CA", Create().SelfRemoval());

    [Fact(DisplayName = "port: a navigation menu target listener subscribed while the root notifies waits for the next change")]
    [Trait("Requirement", "NAV-STA-08")]
    public void A_target_listener_subscribed_during_a_notification_waits() => Assert.Equal("CBA|DCBA", Create().AddDuringPass());

    [Fact(DisplayName = "port: a navigation menu target listener unsubscribed while the root notifies, before its turn, is not notified")]
    [Trait("Requirement", "NAV-STA-08")]
    public void A_target_listener_unsubscribed_before_its_turn_is_not_notified() => Assert.Equal("CB", Create().RemoveBeforeTurn());

    // A notification is a change of the viewport target: the Viewport registers its element, then unregisters it.
    private static ListenerProbe Create()
    {
        NavigationMenuRootContext<string> context = new(
            new NavigationMenuStore("popup", "token", null),
            static () => null,
            static (_, _) => Task.FromResult(true));
        ElementReference target = new("viewport-target");
        return new ListenerProbe(
            context.AddTargetListener,
            context.RemoveTargetListener,
            () => context.SetViewportTarget(context.ViewportTarget is null ? target : null),
            () => context.TargetListenerSlots);
    }
}
