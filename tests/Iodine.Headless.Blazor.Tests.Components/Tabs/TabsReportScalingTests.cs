using Bunit;
using Microsoft.AspNetCore.Components;
using static Iodine.Headless.Blazor.Tests.Components.TabsTestContext;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The cost of a tab list's report of its tabs' order (ADR 16, no O(n²) over items; the follow-up of the item registries,
/// 2026-12-02): the list joins each tab the composite module reports to its registry by element id (TAB-STA-04), and a scan
/// of the registry per reported tab made a report of n tabs cost O(n²). The cost is the registry's own count of the tabs
/// its lookups by element id compare, not a wall time, as <c>StoreScalingTests</c> counts the store's subscriptions.
/// </summary>
public sealed class TabsReportScalingTests : IDisposable
{
    private const int Small = 100;
    private const int Large = Small * 8;

    // A tab is read once as the report's lookup is built and once as the report joins it. A scan per reported tab, as the
    // list made before, reads hundreds of tabs per tab here.
    private const int ReadsPerTab = 4;

    private readonly TabsTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: a list's report of n tabs grows linearly with n")]
    [Trait("Requirement", "TAB-STA-04")]
    public async Task A_lists_report_of_n_tabs_grows_linearly_with_n()
    {
        long small = await ReportAsync(Small);
        long large = await ReportAsync(Large);

        Assert.True(small <= ReadsPerTab * Small, $"A report of {Small} tabs read {small} tabs, over {ReadsPerTab} per tab.");
        Assert.True(large <= ReadsPerTab * Large, $"A report of {Large} tabs read {large} tabs, over {ReadsPerTab} per tab.");
        Assert.True(large < small * 9, $"A report of {Large} tabs read {large} tabs, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // The tabs mount, then the composite module reports their order.
    private async Task<long> ReportAsync(int count)
    {
        RenderFragment[] tabs = new RenderFragment[count];
        for (int i = 0; i < count; i++)
        {
            tabs[i] = Tab(i);
        }

        IRenderedComponent<TabsRoot<int>> cut = test.Context.Render<TabsRoot<int>>(p => p
            .Add(x => x.DefaultValue, 0)
            .AddChildContent(List(tabs)));
        await test.ReportTabsAsync(cut);

        Assert.Equal(count, cut.Instance.SharedContext.Tabs.Count);
        Assert.Equal(0, cut.Instance.SharedContext.Tabs[0].Value);
        return cut.FindComponent<TabsList>().Instance.Registry.LookupSlots;
    }
}
