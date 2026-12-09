using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The cost of registering and unregistering composite items with a root and with a list (ADR 16, no O(n²) over items;
/// found with the Select registry, 2026-12-02). Base UI keeps a composite's items in a map (<c>useCompositeListItem</c>,
/// <c>CompositeList</c>), whose insertion and deletion are O(1), so mounting or unmounting n items costs O(n). The cost is
/// the behavior's own count of the list slots its registry's bookkeeping touches, not a wall time, as
/// <c>StoreScalingTests</c> counts the store's subscriptions. The root's reported order is measured at L2
/// (<c>CompositeOrderedItemsScalingTests</c>), where the module's report can be played.
/// </summary>
public sealed class CompositeRegistryScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // An item touches one slot as it is added and one as it is removed, its membership tests one each, and at most three of
    // the compactions and renumbering its removal takes part in: 7 per item. A scan per removal, as the registries had
    // before, touches thousands of slots per item here.
    private const int SlotsPerItem = 10;

    [Fact(DisplayName = "port: registering and unregistering n items with a composite root grows linearly with n")]
    [Trait("Requirement", "CMP-STR-01")]
    public void Registering_and_unregistering_n_items_with_a_composite_root_grows_linearly_with_n()
    {
        long small = MountAndUnmountRootItems(Small, lastFirst: true) + MountAndUnmountRootItems(Small, lastFirst: false);
        long large = MountAndUnmountRootItems(Large, lastFirst: true) + MountAndUnmountRootItems(Large, lastFirst: false);

        AssertLinear(small, large);
    }

    [Fact(DisplayName = "port: registering and unregistering n items with a composite list grows linearly with n")]
    [Trait("Requirement", "CMP-STR-01")]
    public void Registering_and_unregistering_n_items_with_a_composite_list_grows_linearly_with_n()
    {
        long small = MountAndUnmountListItems(Small, lastFirst: true) + MountAndUnmountListItems(Small, lastFirst: false);
        long large = MountAndUnmountListItems(Large, lastFirst: true) + MountAndUnmountListItems(Large, lastFirst: false);

        AssertLinear(small, large);
    }

    private static void AssertLinear(long small, long large)
    {
        Assert.True(small <= 2L * SlotsPerItem * Small, $"{Small} items touched {small} slots in the two orders, over {SlotsPerItem} per item and order.");
        Assert.True(large <= 2L * SlotsPerItem * Large, $"{Large} items touched {large} slots in the two orders, over {SlotsPerItem} per item and order.");
        Assert.True(large < small * 9, $"{Large} items touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // Every item registers on its first parameter set, as a root's items mount, then disposes; the last registered first, as
    // Blazor disposes a list's children, or the first, as a list that drops its leading items does.
    private static long MountAndUnmountRootItems(int items, bool lastFirst)
    {
        CompositeRootBehavior root = new(null!, new PartIdGenerator(), static () => { }, static _ => Task.CompletedTask, default(EventCallback));
        CompositeItemBehavior[] mounted = new CompositeItemBehavior[items];
        for (int i = 0; i < items; i++)
        {
            mounted[i] = new CompositeItemBehavior(root.Context, "TestItem");
            mounted[i].SetRegistration("item-" + i, additionalAttributes: null);
        }

        for (int step = 0; step < items; step++)
        {
            mounted[lastFirst ? items - 1 - step : step].Dispose();
        }

        return root.RegistrySlots;
    }

    private static long MountAndUnmountListItems(int items, bool lastFirst)
    {
        CompositeListBehavior list = new(null!, new PartIdGenerator(), static () => { });
        CompositeListItemBehavior[] mounted = new CompositeListItemBehavior[items];
        for (int i = 0; i < items; i++)
        {
            mounted[i] = new CompositeListItemBehavior(list.Context, static () => { });
            mounted[i].SetRegistration("item-" + i);
        }

        for (int step = 0; step < items; step++)
        {
            mounted[lastFirst ? items - 1 - step : step].Dispose();
        }

        return list.RegistrySlots;
    }
}
