using Bunit;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The cost of unmounting the items of a composite root that joined the module's order report (ADR 16, no O(n²) over items;
/// found with the Select registry, 2026-12-02). Each removed item left the registry and the reported order, each a scan,
/// so unmounting n reported items cost O(n²); Base UI's map deletes in O(1). The cost is the behavior's own count of the
/// list slots its registry's bookkeeping touches, not a wall time, as <c>StoreScalingTests</c> counts the store's
/// subscriptions. The registry alone, without a report, is measured at L1 (<c>CompositeRegistryScalingTests</c>).
/// </summary>
public sealed class CompositeOrderedItemsScalingTests : IDisposable
{
    private const int Small = 400;
    private const int Large = Small * 4;

    // An item touches one slot as it registers, one as it leaves each of the two lists, its membership tests one each, and
    // at most three of the compactions and renumbering its removal takes part in, per list. Two scans per removal, as the
    // lists had before, touch hundreds of slots per item here.
    private const int SlotsPerItem = 16;

    private readonly CompositeTestContext host = new();

    private BunitContext Context => host.Context;

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: unmounting n reported items of a composite root grows linearly with n")]
    [Trait("Requirement", "CMP-EVT-03")]
    public void Unmounting_n_reported_items_of_a_composite_root_grows_linearly_with_n()
    {
        long small = MountReportAndUnmount(Small);
        long large = MountReportAndUnmount(Large);

        Assert.True(small <= SlotsPerItem * Small, $"{Small} items touched {small} slots, over {SlotsPerItem} per item.");
        Assert.True(large <= SlotsPerItem * Large, $"{Large} items touched {large} slots, over {SlotsPerItem} per item.");
        Assert.True(large < small * 5, $"{Large} items touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 4, quadratic about 16).");
    }

    // The items mount, the module reports their order, then the root renders without them, so Blazor disposes them all.
    private long MountReportAndUnmount(int count)
    {
        string[] labels = new string[count];
        for (int i = 0; i < count; i++)
        {
            labels[i] = "item-" + i;
        }

        IRenderedComponent<TestCompositeRoot> cut = Context.Render<TestCompositeRoot>(p => p
            .Add(x => x.ReportItems, true)
            .AddChildContent(CompositeItems.Of(labels)));
        string[] ids = CompositeTestContext.RenderedItemIds(cut);
        cut.InvokeAsync(() => host.Twin.OnItemsChange($$"""{"ids":[{{string.Join(",", ids.Select(id => "\"" + id + "\""))}}]}"""));
        Assert.Equal(count, cut.Instance.Behavior.OrderedItems.Count);

        cut.Render(p => p
            .Add(x => x.ReportItems, true)
            .AddChildContent(CompositeItems.Of()));

        Assert.Empty(cut.Instance.Behavior.OrderedItems);
        return cut.Instance.Behavior.RegistrySlots;
    }
}
