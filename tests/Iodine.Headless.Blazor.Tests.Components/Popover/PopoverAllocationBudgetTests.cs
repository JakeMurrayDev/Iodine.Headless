using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// ADR 16 rule 7 for Popover: a re-render with unchanged parameters (the parent passing the same values again) of a closed
/// root with its trigger, portal, positioner and popup, measured around bUnit's synchronous render on the test thread. It
/// includes Blazor's own per-render cost of the root and its fixed cascade; the session's and the trigger's comparison of
/// their options sends nothing. The budget was taken from the first measurement and only tightens afterwards.
/// </summary>
[Collection(AllocationBudgetsCollection.Name)]
public sealed class PopoverAllocationBudgetTests : IDisposable
{
    // First measurement 2026-10-28 (arm64, .NET 11 RC2, Release; M4 track 5): 1544 bytes in 3 of 3 runs, for the parent
    // passing the same child content again to a closed root with one trigger. The root and its fixed cascade render; the
    // trigger and the portal, whose parameters are the same fragments, are skipped by Blazor's change detection, and the
    // positioner and popup are not mounted. The session behaviour compares its inputs with the options last sent, so
    // nothing is sent. 2026-10-29 (PR 144's sampler on main): the least of five runs, AllocationSampler.LeastOfFive, as every
    // budget in the collection measures; 1544 in 3 of 3 runs.
    private const long RerenderBudgetBytes = 1544;

    // Audit 2026-12-01 (popover-tooltip F9; .NET 11, Release, arm64, the class alone): 1984 bytes in 4 of 4 runs with the
    // trigger's hover options cached on their inputs, Blazor's own cost of four renders of the trigger; 2560 bytes in 2 of 2
    // runs before, two option records per render built and compared.
    private const long HoverTriggerRerendersBudgetBytes = 1984;

    private readonly PopoverTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "a re-render of a closed root with its parts and unchanged parameters sends nothing and stays within its budget")]
    [Trait("Requirement", "ADR16-7")]
    public void A_rerender_with_unchanged_parameters_sends_nothing_and_stays_within_its_budget()
    {
        RenderFragment content = Content;
        Action<ComponentParameterCollectionBuilder<PopoverRoot<NoPayload>>> parameters = p => p.AddChildContent(content);
        IRenderedComponent<PopoverRoot<NoPayload>> cut = test.Context.Render(parameters);

        for (int i = 0; i < 20; i++)
        {
            cut.Render(parameters);
        }

        int updates = test.InteractionsHandle.Invocations["update"].Count;
        long allocated = AllocationSampler.LeastOfFive(() => cut.Render(parameters));

        Assert.Equal(updates, test.InteractionsHandle.Invocations["update"].Count);
        AllocationSampler.AssertWithinBudget(allocated, RerenderBudgetBytes, "a re-render");
    }

    // Audit 2026-12-01 (popover-tooltip F9): a trigger with OpenOnHover builds its hover options in OnParametersSet and in
    // OnAfterRenderAsync. ADR 16 rule 7: they are built only when one of their inputs changed, as TooltipTrigger's are, so
    // four renders of the trigger with unchanged parameters allocate no option record.
    [Fact(DisplayName = "port: four re-renders of a trigger that opens on hover, with unchanged parameters, send nothing and stay within their budget")]
    [Trait("Requirement", "ADR16-7")]
    public void Rerenders_of_a_trigger_that_opens_on_hover_send_nothing_and_stay_within_their_budget()
    {
        RenderFragment content = HoverContent;
        IRenderedComponent<PopoverRoot<NoPayload>> cut = test.Context.Render<PopoverRoot<NoPayload>>(p => p.AddChildContent(content));
        IRenderedComponent<PopoverTrigger<NoPayload>> trigger = cut.FindComponent<PopoverTrigger<NoPayload>>();
        void RenderFourTimes()
        {
            for (int i = 0; i < 4; i++)
            {
                trigger.Render();
            }
        }

        for (int i = 0; i < 5; i++)
        {
            RenderFourTimes();
        }

        int updates = test.InteractionsHandle.Invocations["update"].Count;
        long allocated = AllocationSampler.LeastOfFive(RenderFourTimes);

        Assert.Equal(updates, test.InteractionsHandle.Invocations["update"].Count);
        AllocationSampler.AssertWithinBudget(allocated, HoverTriggerRerendersBudgetBytes, "four re-renders of a trigger that opens on hover");
    }

    private static void HoverContent(RenderTreeBuilder builder)
    {
        builder.OpenComponent<PopoverTrigger<NoPayload>>(0);
        builder.AddComponentParameter(1, nameof(PopoverTrigger<NoPayload>.OpenOnHover), true);
        builder.AddComponentParameter(2, nameof(PopoverTrigger<NoPayload>.ChildContent), (RenderFragment)(b => b.AddContent(0, "Toggle")));
        builder.CloseComponent();
    }

    private static void Content(RenderTreeBuilder builder)
    {
        builder.OpenComponent<PopoverTrigger<NoPayload>>(0);
        builder.AddComponentParameter(1, nameof(PopoverTrigger<NoPayload>.ChildContent), (RenderFragment)(b => b.AddContent(0, "Toggle")));
        builder.CloseComponent();
        builder.OpenComponent<PopoverPortal>(2);
        builder.AddComponentParameter(3, nameof(PopoverPortal.ChildContent), (RenderFragment)(p =>
        {
            p.OpenComponent<PopoverPositioner>(0);
            p.AddComponentParameter(1, nameof(PopoverPositioner.ChildContent), (RenderFragment)(q =>
            {
                q.OpenComponent<PopoverPopup>(0);
                q.CloseComponent();
            }));
            p.CloseComponent();
        }));
        builder.CloseComponent();
    }
}
