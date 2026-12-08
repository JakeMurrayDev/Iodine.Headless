using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): the audit of
/// 2026-12-01 observed the Combobox parts' report tasks, but a report arrives on the renderer's dispatcher, which runs the
/// work inline, so a callback that throws before any await escaped <c>InvokeAsync</c> to the module's interop call, before
/// a task existed to observe.
/// </summary>
public sealed class ComboboxReportFailureTests : IDisposable
{
    private readonly ComboboxTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: an OnOpenChangeComplete that throws synchronously on the transitions module's report reaches the error boundary")]
    [Trait("Requirement", "CMB-API-08")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_throws_synchronously_reaches_the_error_boundary()
    {
        BunitJSModuleInterop transitions = ReportFailureProbes.RecordTransitions(test.Context.JSInterop);
        IRenderedComponent<RecordingErrorBoundary> cut = test.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<ComboboxHarness>(h => h
                .Add(x => x.StaticItems, ["apple", "banana"])
                .Add(x => x.RootParameters, new Dictionary<string, object?>
                {
                    [nameof(ComboboxRoot<string>.DefaultOpen)] = true,
                    [nameof(ComboboxRoot<string>.OnOpenChangeComplete)] = EventCallback.Factory.Create<bool>(this, (bool _) => throw new InvalidOperationException("The open change completion threw on purpose.")),
                })));
        TransitionsTwin twin = await cut.InvokeAsync(() => ReportFailureProbes.PopupTransitions(transitions));

        await cut.InvokeAsync(() => twin.ReportCompletion(open: true));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change completion threw on purpose.", cut.Instance.Errors[0].Message);
    }
}
