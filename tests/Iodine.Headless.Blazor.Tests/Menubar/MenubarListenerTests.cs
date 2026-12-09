// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// A menubar's two listener lists (ADR 16, no O(n²) over items; the follow-up of the listener lists, 2026-12-03): the
/// subscribers of the bar's values, which each bar menu's root and trigger subscribe to (MBR-API-04), and the subscribers of
/// <c>hasSubmenuOpen</c>, one per bar trigger (MBR-STA-02). Adding and removing n listeners costs O(n) bookkeeping, and each
/// list's pass runs its listeners in the order they were added, over a copy of the list taken when the pass began, whatever
/// a listener subscribes or unsubscribes while it runs.
/// </summary>
public sealed class MenubarListenerTests
{
    [Fact(DisplayName = "port: a menubar adds and removes n value subscribers in time linear in n")]
    [Trait("Requirement", "MBR-API-04")]
    public void Adds_and_removes_n_value_subscribers_in_time_linear_in_n() => ListenerProbe.AssertLinear(CreateValueSubscribers);

    [Fact(DisplayName = "port: a menubar notifies its value subscribers in the order they subscribed")]
    [Trait("Requirement", "MBR-API-04")]
    public void Notifies_its_value_subscribers_in_order() => Assert.Equal("ABC", CreateValueSubscribers().Order());

    [Fact(DisplayName = "port: a menubar value subscriber that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "MBR-API-04")]
    public void A_value_subscriber_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("ABC|AC", CreateValueSubscribers().SelfRemoval());

    [Fact(DisplayName = "port: a menubar value subscriber subscribed while the menubar notifies waits for the next change")]
    [Trait("Requirement", "MBR-API-04")]
    public void A_value_subscriber_subscribed_during_a_notification_waits() => Assert.Equal("ABC|ABCD", CreateValueSubscribers().AddDuringPass());

    [Fact(DisplayName = "port: a menubar value subscriber unsubscribed while the menubar notifies, before its turn, is still notified from the pass's copy")]
    [Trait("Requirement", "MBR-API-04")]
    public void A_value_subscriber_unsubscribed_before_its_turn() => Assert.Equal("ABC", CreateValueSubscribers().RemoveBeforeTurn());

    [Fact(DisplayName = "port: a menubar adds and removes n flag subscribers in time linear in n")]
    [Trait("Requirement", "MBR-STA-02")]
    public void Adds_and_removes_n_flag_subscribers_in_time_linear_in_n() => ListenerProbe.AssertLinear(CreateFlagSubscribers);

    [Fact(DisplayName = "port: a menubar notifies its flag subscribers in the order they subscribed")]
    [Trait("Requirement", "MBR-STA-02")]
    public void Notifies_its_flag_subscribers_in_order() => Assert.Equal("ABC", CreateFlagSubscribers().Order());

    [Fact(DisplayName = "port: a menubar flag subscriber that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "MBR-STA-02")]
    public void A_flag_subscriber_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("ABC|AC", CreateFlagSubscribers().SelfRemoval());

    [Fact(DisplayName = "port: a menubar flag subscriber subscribed while the menubar notifies waits for the next flip")]
    [Trait("Requirement", "MBR-STA-02")]
    public void A_flag_subscriber_subscribed_during_a_notification_waits() => Assert.Equal("ABC|ABCD", CreateFlagSubscribers().AddDuringPass());

    [Fact(DisplayName = "port: a menubar flag subscriber unsubscribed while the menubar notifies, before its turn, is still notified from the pass's copy")]
    [Trait("Requirement", "MBR-STA-02")]
    public void A_flag_subscriber_unsubscribed_before_its_turn() => Assert.Equal("ABC", CreateFlagSubscribers().RemoveBeforeTurn());

    private static MenubarContext NewBar() => new(static () => { }, static _ => Task.CompletedTask);

    // A notification is a change of the bar's values: its Disabled flips.
    private static ListenerProbe CreateValueSubscribers()
    {
        MenubarContext bar = NewBar();
        Dictionary<Action, IDisposable> subscriptions = new(ReferenceEqualityComparer.Instance);
        return new ListenerProbe(
            listener => subscriptions[listener] = bar.Subscribe(listener),
            listener => subscriptions[listener].Dispose(),
            () => bar.SetValues(bar.Modal, !bar.Disabled, bar.Orientation, bar.RootId),
            () => bar.ListenerSlots);
    }

    // A notification is a flip of the flag: a bar menu reports it opened, then that it closed with another reason.
    private static ListenerProbe CreateFlagSubscribers()
    {
        MenubarContext bar = NewBar();
        MenuRootContext menu = new MenuStore<NoPayload>("popup", "token").CreateContext("Menu");
        Dictionary<Action, IDisposable> subscriptions = new(ReferenceEqualityComparer.Instance);
        return new ListenerProbe(
            listener => subscriptions[listener] = bar.SubscribeToFlag(listener),
            listener => subscriptions[listener].Dispose(),
            () => bar.OnMenuOpenChange(menu, !bar.HasSubmenuOpen, EventReason.OutsidePress),
            () => bar.ListenerSlots);
    }
}
