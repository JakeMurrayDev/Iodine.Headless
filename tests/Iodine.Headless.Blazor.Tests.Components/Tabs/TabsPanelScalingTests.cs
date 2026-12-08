using Bunit;
using Microsoft.AspNetCore.Components;
using static Iodine.Headless.Blazor.Tests.Components.TabsTestContext;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The cost of the tabs root's work per tab and per panel (ADR 16, no O(n²) over items; the follow-up of the item registries,
/// 2026-12-02): mounting n tabs and their n panels, the list's report of the tabs and unmounting them all. A panel's
/// registration (TAB-STA-21) notified every listener of the root, and each tab's listener looked its panel up with a scan of
/// the registry (TAB-ARIA-05), so mounting n panels cost O(n²) listener calls and more lookups; each panel looked its tab up
/// with a scan of the reported tabs (TAB-ARIA-08). The cost is the root context's own count of its listener calls, its
/// lookups' reads and its listener lists' bookkeeping, not a wall time, as <c>StoreScalingTests</c> counts the store's
/// subscriptions.
/// </summary>
public sealed class TabsPanelScalingTests
{
    private const int Small = 100;
    private const int Large = Small * 8;

    // Per tab and panel: their listeners' bookkeeping (a few slots each), the report's notification (both passes of the tab's
    // listener and the panel's, one lookup each) and the panel's registration and removal (the tab with its value notified,
    // one lookup). A notification of every listener per registration, as the root made before, costs hundreds per item here.
    private const int WorkPerItem = 40;

    [Fact(DisplayName = "port: mounting, reporting and unmounting n tabs and their panels grows linearly with n")]
    [Trait("Requirement", "TAB-STA-21")]
    public async Task Mounting_reporting_and_unmounting_n_tabs_and_their_panels_grows_linearly_with_n()
    {
        long small = await MountReportAndUnmountAsync(Small);
        long large = await MountReportAndUnmountAsync(Large);

        Assert.True(small <= WorkPerItem * Small, $"{Small} tabs and panels cost {small}, over {WorkPerItem} per pair.");
        Assert.True(large <= WorkPerItem * Large, $"{Large} tabs and panels cost {large}, over {WorkPerItem} per pair.");
        Assert.True(large < small * 9, $"{Large} tabs and panels cost {large}, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // The tabs and the panels mount, kept mounted so that every panel registers, the composite module reports the tabs' order,
    // then the root renders without them, so Blazor disposes them all. Each size has its own context, whose twins are its own.
    private static async Task<long> MountReportAndUnmountAsync(int count)
    {
        using TabsTestContext test = new();
        RenderFragment[] tabs = new RenderFragment[count];
        RenderFragment[] panels = new RenderFragment[count];
        for (int i = 0; i < count; i++)
        {
            tabs[i] = Tab(i);
            panels[i] = KeptPanel(i);
        }

        IRenderedComponent<TabsRoot<int>> cut = test.Context.Render<TabsRoot<int>>(p => p
            .Add(x => x.DefaultValue, 0)
            .AddChildContent(Fragments(List(tabs), Fragments(panels))));
        await test.ReportTabsAsync(cut);
        Assert.Equal(count, cut.Instance.SharedContext.Tabs.Count);
        Assert.Equal(cut.Find($"[data-testid=panel-{count - 1}]").Id, cut.Find($"[data-testid=tab-{count - 1}]").GetAttribute("aria-controls"));

        cut.Render(p => p
            .Add(x => x.DefaultValue, 0)
            .AddChildContent(Fragments()));
        Assert.Empty(cut.FindAll("[role=tab]"));

        TabsRootContext<int> root = cut.Instance.SharedContext;
        return root.ListenerCalls + root.LookupSlots + root.ListenerSlots;
    }
}
