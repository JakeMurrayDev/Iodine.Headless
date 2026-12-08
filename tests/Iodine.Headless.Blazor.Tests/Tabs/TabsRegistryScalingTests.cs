using Iodine.Headless.Blazor.Interop;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The cost of registering and unregistering a list's tabs (ADR 16, no O(n²) over items; found with the Select registry,
/// 2026-12-02). The list keeps its tabs for the module's reports by element id (TAB-STA-04's registry); mounting or
/// unmounting n tabs costs O(n) bookkeeping. The cost is the context's own count of the list slots its registry's
/// bookkeeping touches, not a wall time, as <c>StoreScalingTests</c> counts the store's subscriptions.
/// </summary>
public sealed class TabsRegistryScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // A tab touches one slot as it is added and one as it is removed, its membership tests one each, and at most three of
    // the compactions and renumbering its removal takes part in: 7 per tab. A scan per removal, as the registry had before,
    // touches thousands of slots per tab here.
    private const int SlotsPerTab = 10;

    [Fact(DisplayName = "port: registering and unregistering n tabs with a list grows linearly with n")]
    [Trait("Requirement", "TAB-STA-04")]
    public void Registering_and_unregistering_n_tabs_with_a_list_grows_linearly_with_n()
    {
        long small = MountAndUnmount(Small, lastFirst: true) + MountAndUnmount(Small, lastFirst: false);
        long large = MountAndUnmount(Large, lastFirst: true) + MountAndUnmount(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerTab * Small, $"{Small} tabs touched {small} slots in the two orders, over {SlotsPerTab} per tab and order.");
        Assert.True(large <= 2L * SlotsPerTab * Large, $"{Large} tabs touched {large} slots in the two orders, over {SlotsPerTab} per tab and order.");
        Assert.True(large < small * 9, $"{Large} tabs touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // Every tab registers, as a list's tabs mount, then unregisters; the last registered first, as Blazor disposes a list's
    // children, or the first, as a list that drops its leading tabs does.
    private static long MountAndUnmount(int tabs, bool lastFirst)
    {
        TabsListContext list = new(static () => { });
        Tab[] mounted = new Tab[tabs];
        for (int i = 0; i < tabs; i++)
        {
            mounted[i] = new Tab("tab-" + i);
            list.Register(mounted[i]);
        }

        for (int step = 0; step < tabs; step++)
        {
            list.Unregister(mounted[lastFirst ? tabs - 1 - step : step]);
        }

        return list.RegistrySlots;
    }

    // A tab with no consumer handler, as the list's registry sees it.
    private sealed class Tab(string elementId) : TabsTabEntry
    {
        public override string ElementId { get; } = elementId;

        public override bool Disabled => false;

        public override bool HasConsumerClick => false;

        public override bool HasConsumerFocus => false;

        public override DecisionPolicy DecideActivation(EventSnapshot snapshot, TabsActivationDirection direction) => DecisionPolicy.Run;

        public override Task ActivateAsync(EventSnapshot snapshot, TabsActivationDirection direction) => Task.CompletedTask;

        public override Task RunConsumerHandlerAsync(EventSnapshot snapshot) => Task.CompletedTask;
    }
}
