// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The fieldset's listener list, which the fields subscribe to one each (ADR 16, no O(n²) over items; the follow-up of the
/// item registries, 2026-12-02): adding and removing n listeners costs O(n) bookkeeping, and a notification runs the
/// listeners in the order they were added, reaching a listener added during the pass, whatever a listener subscribes or unsubscribes while it runs.
/// </summary>
public sealed class FieldsetListenerTests
{
    [Fact(DisplayName = "port: a fieldset adds and removes n listeners in time linear in n")]
    [Trait("Requirement", "FST-STR-01")]
    public void Adds_and_removes_n_listeners_in_time_linear_in_n() => ListenerProbe.AssertLinear(Create);

    [Fact(DisplayName = "port: a fieldset notifies its listeners in the order they were added")]
    [Trait("Requirement", "FST-STR-01")]
    public void Notifies_its_listeners_in_order() => Assert.Equal("ABC", Create().Order());

    [Fact(DisplayName = "port: a fieldset listener that unsubscribes itself while notified leaves the others notified")]
    [Trait("Requirement", "FST-STR-01")]
    public void A_listener_that_unsubscribes_itself_leaves_the_others_notified() => Assert.Equal("ABC|AC", Create().SelfRemoval());

    [Fact(DisplayName = "port: a fieldset listener subscribed while the fieldset notifies runs in the same pass")]
    [Trait("Requirement", "FST-STR-01")]
    public void A_listener_subscribed_during_a_notification() => Assert.Equal("ABCD|ABCD", Create().AddDuringPass());

    [Fact(DisplayName = "port: a fieldset listener unsubscribed while the fieldset notifies, before its turn, is not notified")]
    [Trait("Requirement", "FST-STR-01")]
    public void A_listener_unsubscribed_before_its_turn() => Assert.Equal("AB", Create().RemoveBeforeTurn());

    private static ListenerProbe Create()
    {
        FieldsetRootContext context = new(null);
        bool disabled = false;
        return new ListenerProbe(context.AddListener, context.RemoveListener, () => context.SetDisabled(disabled = !disabled), () => context.ListenerSlots);
    }
}
