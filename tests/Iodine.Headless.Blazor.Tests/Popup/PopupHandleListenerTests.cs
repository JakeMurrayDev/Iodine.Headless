// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The popup handle's store listeners, which the detached triggers of a handle subscribe to one each (ADR 16, no O(n²) over
/// items; the follow-up of the listener lists, 2026-12-03): adding and removing n listeners costs O(n) bookkeeping, and a
/// change of the exposed store runs the listeners in the order they were added, over a copy of the list taken when the pass
/// began, whatever a listener subscribes or unsubscribes while it runs (PSH-STA-36).
/// </summary>
public sealed class PopupHandleListenerTests
{
    [Fact(DisplayName = "port: a popup handle adds and removes n store listeners in time linear in n")]
    [Trait("Requirement", "PSH-STA-36")]
    public void Adds_and_removes_n_store_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(Create);

    [Fact(DisplayName = "port: a popup handle notifies its store listeners in the order they were added")]
    [Trait("Requirement", "PSH-STA-36")]
    public void Notifies_its_store_listeners_in_order() => Assert.Equal("ABC", Create().Order());

    [Fact(DisplayName = "port: a popup handle store listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "PSH-STA-36")]
    public void A_store_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("ABC|AC", Create().SelfRemoval());

    [Fact(DisplayName = "port: a popup handle store listener subscribed while the handle notifies waits for the next change")]
    [Trait("Requirement", "PSH-STA-36")]
    public void A_store_listener_subscribed_during_a_notification() => Assert.Equal("ABC|ABCD", Create().AddDuringPass());

    [Fact(DisplayName = "port: a popup handle store listener unsubscribed while the handle notifies, before its turn, is still notified from the pass's copy")]
    [Trait("Requirement", "PSH-STA-36")]
    public void A_store_listener_unsubscribed_before_its_turn() => Assert.Equal("ABC", Create().RemoveBeforeTurn());

    // A notification is a change of the exposed store: a root attaches, then detaches.
    private static ListenerProbe Create()
    {
        FakeStoreHandle<NoPayload> handle = new();
        Dictionary<Action, IDisposable> subscriptions = new(ReferenceEqualityComparer.Instance);
        IDisposable? attached = null;
        return new ListenerProbe(
            listener => subscriptions[listener] = handle.SubscribeStore(listener),
            listener => subscriptions[listener].Dispose(),
            () =>
            {
                if (attached is null)
                {
                    attached = handle.AttachStore(new FakePopupStore<NoPayload>());
                }
                else
                {
                    attached.Dispose();
                    attached = null;
                }
            },
            () => handle.StoreListenerSlots);
    }
}
