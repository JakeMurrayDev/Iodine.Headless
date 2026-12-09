using Iodine.Headless.Blazor.Utilities;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The cost of registering and unregistering select items (ADR 16, no O(n²) over items; left open by the Select audit's
/// fix phase, docs/_qa-notes.md 2026-12-01). Base UI keeps its items in a registry whose insertion and deletion are O(1)
/// (<c>useCompositeListItem</c>'s map), so mounting or unmounting n items costs O(n). The cost is the store's own count of
/// the list slots its registration order's bookkeeping touches, not a wall time, as <c>StoreScalingTests</c> counts the
/// store's subscriptions.
/// </summary>
public sealed class SelectRegistryScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // An item touches one slot as it is added and one as it is removed, its membership tests one each, and at most three of
    // the compactions and renumbering its removal takes part in: 7 per item. A scan per registration and per removal, as
    // the order had before, touches thousands of slots per item here.
    private const int SlotsPerItem = 10;

    [Fact(DisplayName = "port: registering and unregistering n select items grows linearly with n")]
    [Trait("Requirement", "SEL-STA-05")]
    public void Registering_and_unregistering_n_select_items_grows_linearly_with_n()
    {
        long small = MountAndUnmount(Small, lastFirst: true) + MountAndUnmount(Small, lastFirst: false);
        long large = MountAndUnmount(Large, lastFirst: true) + MountAndUnmount(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerItem * Small, $"{Small} items touched {small} slots in the two orders, over {SlotsPerItem} per item and order.");
        Assert.True(large <= 2L * SlotsPerItem * Large, $"{Large} items touched {large} slots in the two orders, over {SlotsPerItem} per item and order.");
        Assert.True(large < small * 9, $"{Large} items touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // A guard of the order the base already kept, through the slots, the removed ones and the compaction (ADR 11 Amendments
    // 2026-11-19, a coverage title). Before the list's first order report, autofill reads the items in registration order
    // (SEL-FRM-18), so the first registered item whose label is the filled text names the value.
    [Fact(DisplayName = "port: before an order report, autofill reads the items in registration order, a re-registered item last")]
    [Trait("Requirement", "SEL-FRM-18")]
    [Trait("Coverage", "registry-2026-12-02")]
    public void Before_an_order_report_autofill_reads_the_items_in_registration_order()
    {
        SelectStore<string> store = new("popup", "session", logger: null);
        SelectItemRegistration<string>[] registrations = new SelectItemRegistration<string>[40];
        for (int i = 0; i < registrations.Length; i++)
        {
            registrations[i] = new SelectItemRegistration<string>("item-" + i) { Slot = new ItemSlot<string>("value-" + i, true), Label = "same" };
            store.Register(registrations[i]);
        }

        Assert.Equal("value-0", store.MatchAutofill("same")?.Value);

        // Every even item goes, from the front, so the compaction runs; then 0 comes back, last, and 1 registers again,
        // which keeps its slot.
        for (int i = 0; i < registrations.Length; i += 2)
        {
            store.Unregister(registrations[i]);
        }

        Assert.Equal("value-1", store.MatchAutofill("same")?.Value);

        store.Register(registrations[0]);
        store.Register(registrations[1]);
        Assert.Equal("value-1", store.MatchAutofill("same")?.Value);

        // Every odd item goes too: 0, registered again last, is the only one left.
        for (int i = 1; i < registrations.Length; i += 2)
        {
            store.Unregister(registrations[i]);
        }

        Assert.Equal("value-0", store.MatchAutofill("same")?.Value);

        // An item unregistered twice, or never registered, changes nothing.
        store.Unregister(registrations[1]);
        store.Unregister(new SelectItemRegistration<string>("stranger"));
        Assert.Equal("value-0", store.MatchAutofill("same")?.Value);

        store.Unregister(registrations[0]);
        Assert.Null(store.MatchAutofill("same"));
    }

    // Every item registers, as a list's items mount, then unregisters; the last registered first, as Blazor disposes a list's
    // children, or the first, as a list that drops its leading items does.
    private static long MountAndUnmount(int items, bool lastFirst)
    {
        SelectStore<string> store = new("popup", "session", logger: null);
        SelectItemRegistration<string>[] registrations = new SelectItemRegistration<string>[items];
        for (int i = 0; i < items; i++)
        {
            registrations[i] = new SelectItemRegistration<string>("item-" + i) { Slot = new ItemSlot<string>("value-" + i, true) };
            store.Register(registrations[i]);
        }

        for (int step = 0; step < items; step++)
        {
            store.Unregister(registrations[lastFirst ? items - 1 - step : step]);
        }

        return store.RegistrySlots;
    }
}
