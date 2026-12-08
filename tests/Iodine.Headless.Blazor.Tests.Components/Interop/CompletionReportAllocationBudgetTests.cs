using Iodine.Headless.Blazor.Interop;
using Bunit;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// ADR 16 rule 7 for the completion reports of the <c>transitions</c> and <c>collapsible</c> modules: a report that answers
/// the part's current open revision is read from its JSON in place and allocates nothing, as the NavigationMenu Viewport's
/// exit report does (<see cref="NavigationMenuAllocationBudgetTests"/>). Measured around the twin's JS-invokable method on
/// the test thread, the least of five runs after a warm-up.
/// </summary>
[Collection(AllocationBudgetsCollection.Name)]
public sealed class CompletionReportAllocationBudgetTests : BunitContext
{
    // First measurement 2026-12-03 (arm64, .NET 11, Release): 0 bytes for each report.
    private const long CompletionReportBudgetBytes = 0;

    // ADR 04 Amendments 2026-12-03: every popup part, indicator, Tabs panel, Field.Error, Avatar image and Toast root
    // receives this report at the end of each side of its cycle.
    [Fact(DisplayName = "port: a transitions completion report allocates nothing")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Requirement", "TRN-EVT-01")]
    public void A_transitions_completion_report_allocates_nothing()
    {
        TransitionsTwin twin = new(JSInterop.JSRuntime) { OpenRevision = static () => 3 };
        int exits = 0;
        twin.TransitionCompleted += open => exits += open ? 0 : 1;
        const string Payload = """{"open":false,"revision":3}""";
        twin.OnTransitionComplete(Payload);

        long allocated = AllocationSampler.LeastOfFive(() => twin.OnTransitionComplete(Payload));

        Assert.Equal(6, exits);
        AllocationSampler.AssertWithinBudget(allocated, CompletionReportBudgetBytes, "a transitions completion report");
    }

    [Fact(DisplayName = "port: the Collapsible panel's exit report allocates nothing")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Requirement", "COL-ANI-16")]
    public void The_collapsible_panels_exit_report_allocates_nothing()
    {
        CollapsibleTwin twin = new(JSInterop.JSRuntime) { OpenRevision = static () => 3 };
        int exits = 0;
        twin.ExitCompleted += () => exits++;
        const string Payload = """{"open":false,"revision":3}""";
        twin.OnTransitionComplete(Payload);

        long allocated = AllocationSampler.LeastOfFive(() => twin.OnTransitionComplete(Payload));

        Assert.Equal(6, exits);
        AllocationSampler.AssertWithinBudget(allocated, CompletionReportBudgetBytes, "a Collapsible panel's exit report");
    }
}
