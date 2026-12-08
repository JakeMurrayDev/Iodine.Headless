using Bunit;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): an
/// <c>OnOpenChangeComplete</c> that the popup's <c>transitions</c> report runs fails into the error boundary, never into a
/// discarded task. The popup's behaviour is the one Dialog, AlertDialog and Drawer share.
/// </summary>
public sealed class AlertDialogReportFailureTests : IDisposable
{
    private readonly DialogTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: an OnOpenChangeComplete that fails after an await on the transitions module's report reaches the error boundary")]
    [Trait("Requirement", "DLG-API-05")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_fails_after_an_await_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = test.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<AlertDialogHarness>(h => h
                .Add(x => x.DefaultOpen, true)
                .Add(x => x.OnCompleteAsync, (bool _) => ReportFailureProbes.FailAfterAwait("The open change completion failed on purpose."))));

        await test.CompletePopupTransitionAsync(cut, open: true);

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change completion failed on purpose.", cut.Instance.Errors[0].Message);
    }
}
