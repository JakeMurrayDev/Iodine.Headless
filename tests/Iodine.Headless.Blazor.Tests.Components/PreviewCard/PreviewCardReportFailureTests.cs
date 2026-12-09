using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): an
/// <c>OnOpenChangeComplete</c> run by the <c>transitions</c> module's report or by the imperative <c>Unmount()</c> fails into
/// the error boundary, never into a discarded task.
/// </summary>
public sealed class PreviewCardReportFailureTests : IDisposable
{
    private readonly PreviewCardTestContext host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: an OnOpenChangeComplete that fails after an await on the transitions module's report reaches the error boundary")]
    [Trait("Requirement", "PRV-API-04")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_fails_after_an_await_reaches_the_error_boundary()
    {
        BunitJSModuleInterop transitions = ReportFailureProbes.RecordTransitions(host.Context.JSInterop);
        IRenderedComponent<RecordingErrorBoundary> cut = host.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<PreviewCardBasicHost>(h => h
                .Add(x => x.DefaultOpen, true)
                .Add(x => x.OnOpenChangeComplete, EventCallback.Factory.Create<bool>(this, (bool _) => ReportFailureProbes.FailAfterAwait("The open change completion failed on purpose.")))));
        TransitionsTwin twin = await cut.InvokeAsync(() => ReportFailureProbes.PopupTransitions(transitions));

        await cut.InvokeAsync(() => twin.ReportCompletion(open: true));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change completion failed on purpose.", cut.Instance.Errors[0].Message);
    }

    [Fact(DisplayName = "port: an OnOpenChangeComplete that fails after an await when Unmount() ends the closing phase reaches the error boundary")]
    [Trait("Requirement", "PRV-API-05")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_fails_after_an_await_when_Unmount_ends_the_closing_phase_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = host.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<PreviewCardBasicHost>(h => h
                .Add(x => x.DefaultOpen, true)
                .Add(x => x.OnOpenChange, EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(this, args => ((OpenChangeEventDetails)args.Details).PreventUnmountOnClose()))
                .Add(x => x.OnOpenChangeComplete, EventCallback.Factory.Create<bool>(this, (bool open) => open ? Task.CompletedTask : ReportFailureProbes.FailAfterAwait("The close completion failed on purpose.")))));
        PreviewCardRoot<NoPayload> root = cut.FindComponent<PreviewCardBasicHost>().Instance.Root!;
        await cut.InvokeAsync(() => root.CloseAsync());

        await cut.InvokeAsync(root.Unmount);

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The close completion failed on purpose.", cut.Instance.Errors[0].Message);
    }
}
