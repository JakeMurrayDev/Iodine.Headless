using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.JSInterop;

// The namespace is the project's root: a namespace named after the family would hide the parts' types.
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): an <c>OnClose</c>
/// that the <c>toast</c> module's Escape report runs and an <c>OnRemove</c> that the <c>transitions</c> module's exit report
/// runs fail into the error boundary, never into a discarded task (audit F9 covered the manager's posted calls and the
/// store's timers; these are the Root's reports).
/// </summary>
public sealed class ToastReportFailureTests : IDisposable
{
    private readonly ToastTestContext test = new();

    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: an OnClose that throws on the toast module's Escape report reaches the error boundary")]
    [Trait("Requirement", "TST-EVT-01")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnClose_that_throws_on_the_toast_modules_Escape_report_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = test.Context.Render<RecordingErrorBoundary>(p => p.AddChildContent<ToastHost>());
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "a", Title = "title", OnClose = () => throw new InvalidOperationException("OnClose failed on purpose.") }));
        ToastTwin twin = await cut.InvokeAsync(() => cut.FindComponent<ToastRoot<NoPayload>>().Instance.Twin!);

        await cut.InvokeAsync(() => twin.OnReport("""{"revision":1,"kind":"escape"}"""));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("OnClose failed on purpose.", cut.Instance.Errors[0].Message);
    }

    // The pre-release audit's popup F3, every consumer of the transitions module's completion (ADR 04 Amendments
    // 2026-12-03): on Server the first exit's end can reach C# after C# applied a second open change and a third, whose
    // batches the page had not applied when it reported. The revisions are the part's count of open changes: the module
    // stamps the last count it received plus the changes it applied since.
    [Fact(DisplayName = "port: an exit completion that a re-add and a second close overtook keeps the toast until the second exit ends")]
    [Trait("Requirement", "TST-ANI-07")]
    [Trait("Requirement", "TRN-ANI-18")]
    public async Task An_exit_completion_that_a_re_add_and_a_second_close_overtook_keeps_the_toast()
    {
        BunitJSModuleInterop transitions = ReportFailureProbes.RecordTransitions(test.Context.JSInterop);
        IRenderedComponent<RecordingErrorBoundary> cut = test.Context.Render<RecordingErrorBoundary>(p => p.AddChildContent<ToastHost>());
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "a", Title = "title" }));
        test.Run(cut, () => test.Manager.Close("a"));
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "a", Title = "title" }));
        test.Run(cut, () => test.Manager.Close("a"));
        TransitionsTwin twin = await cut.InvokeAsync(() => ((DotNetObjectReference<TransitionsTwin>)transitions.Invocations["attach"][^1].Arguments[2]!).Value);

        // The first close's end: the update of that close carried count 1.
        await cut.InvokeAsync(() => twin.OnTransitionComplete("""{"open":false,"revision":2}"""));
        Assert.Single(cut.FindComponents<ToastRoot<NoPayload>>());

        await cut.InvokeAsync(() => twin.OnTransitionComplete("""{"open":false,"revision":4}"""));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindComponents<ToastRoot<NoPayload>>()));
    }

    [Fact(DisplayName = "port: an OnRemove that throws on the transitions module's exit report reaches the error boundary")]
    [Trait("Requirement", "TST-EVT-03")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnRemove_that_throws_on_the_transitions_modules_exit_report_reaches_the_error_boundary()
    {
        BunitJSModuleInterop transitions = ReportFailureProbes.RecordTransitions(test.Context.JSInterop);
        IRenderedComponent<RecordingErrorBoundary> cut = test.Context.Render<RecordingErrorBoundary>(p => p.AddChildContent<ToastHost>());
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "a", Title = "title", OnRemove = () => throw new InvalidOperationException("OnRemove failed on purpose.") }));
        test.Run(cut, () => test.Manager.Close("a"));
        TransitionsTwin twin = await cut.InvokeAsync(() => ((DotNetObjectReference<TransitionsTwin>)transitions.Invocations["attach"][^1].Arguments[2]!).Value);

        await cut.InvokeAsync(() => twin.ReportCompletion(open: false));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("OnRemove failed on purpose.", cut.Instance.Errors[0].Message);
    }
}
