using Bunit;
using Iodine.Headless.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): a consumer callback
/// that a module's report runs outside any part's dispatch fails into the error boundary, never into a discarded task.
/// </summary>
public sealed class PopoverReportFailureTests : IDisposable
{
    private const string FocusOutJson = """{"kind":"FocusEvent","type":"focusout","key":null,"code":null,"altKey":false,"ctrlKey":false,"metaKey":false,"shiftKey":false,"pointerType":null,"detail":0,"buttons":0,"target":null,"defaultPrevented":false,"timeStamp":12.5}""";

    private readonly PopoverTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: an OnOpenChangeComplete that fails after an await on the transitions module's report reaches the error boundary")]
    [Trait("Requirement", "POP-API-04")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_fails_after_an_await_reaches_the_error_boundary()
    {
        BunitJSModuleInterop transitions = ReportFailureProbes.RecordTransitions(test.Context.JSInterop);
        IRenderedComponent<RecordingErrorBoundary> cut = Render(new PopoverSpec
        {
            DefaultOpen = true,
            OnOpenChangeComplete = EventCallback.Factory.Create<bool>(this, (bool _) => ReportFailureProbes.FailAfterAwait("The open change completion failed on purpose.")),
        });
        TransitionsTwin twin = await cut.InvokeAsync(() => ReportFailureProbes.PopupTransitions(transitions));

        await cut.InvokeAsync(() => twin.OnTransitionComplete("""{"open":true}"""));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change completion failed on purpose.", cut.Instance.Errors[0].Message);
    }

    // The report arrives on the renderer's dispatcher (Server's interop dispatch; every call on WebAssembly), which runs the
    // part's work inline: a synchronous throw escaped InvokeAsync to the module's interop call, where it became an error in
    // the browser's console instead of reaching the error boundary.
    [Fact(DisplayName = "port: an OnOpenChangeComplete that throws synchronously on the transitions module's report reaches the error boundary")]
    [Trait("Requirement", "POP-API-04")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_throws_synchronously_reaches_the_error_boundary()
    {
        BunitJSModuleInterop transitions = ReportFailureProbes.RecordTransitions(test.Context.JSInterop);
        IRenderedComponent<RecordingErrorBoundary> cut = Render(new PopoverSpec
        {
            DefaultOpen = true,
            OnOpenChangeComplete = EventCallback.Factory.Create<bool>(this, (bool _) => throw new InvalidOperationException("The open change completion threw on purpose.")),
        });
        TransitionsTwin twin = await cut.InvokeAsync(() => ReportFailureProbes.PopupTransitions(transitions));

        await cut.InvokeAsync(() => twin.OnTransitionComplete("""{"open":true}"""));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change completion threw on purpose.", cut.Instance.Errors[0].Message);
    }

    [Fact(DisplayName = "port: an OnOpenChange that throws on a focused trigger guard's close reaches the error boundary")]
    [Trait("Requirement", "POP-FOC-04")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChange_that_throws_on_a_focused_trigger_guards_close_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = Render(new PopoverSpec
        {
            OnOpenChange = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(this, args =>
            {
                if (!args.Value)
                {
                    throw new InvalidOperationException("The guard's close failed on purpose.");
                }
            }),
        });
        await cut.InvokeAsync(() => test.TriggerTwin("trigger-1").OnPress($$"""{"open":true,"reason":"trigger-press","triggerId":"trigger-1","interactionType":"mouse","event":{{PopoverTestContext.Click()}}}"""));
        PopupTwin twin = await cut.InvokeAsync(() => test.PopupTwinOf("trigger"));

        await cut.InvokeAsync(() => twin.OnGuardFocus("""{"guard":"before","event":{"kind":"FocusEvent","type":"focusin"}}"""));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The guard's close failed on purpose.", cut.Instance.Errors[0].Message);
    }

    // FLT-FOC-11: every focus-out close request is answered, so the module re-arms; the answer goes before the failure, since
    // the error boundary may remove the popup (the Drawer audit's answer-first rule, 2026-12-01).
    [Fact(DisplayName = "port: an OnOpenChange that throws on the focus manager's focus-out close is answered, then reaches the error boundary")]
    [Trait("Requirement", "FLT-FOC-11")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChange_that_throws_on_the_focus_managers_focus_out_close_is_answered_then_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = Render(new PopoverSpec
        {
            DefaultOpen = true,
            OnOpenChange = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(this, args =>
            {
                if (!args.Value)
                {
                    throw new InvalidOperationException("The focus-out close failed on purpose.");
                }
            }),
        });
        FocusManagerTwin twin = await cut.InvokeAsync(() => ((DotNetObjectReference<FocusManagerTwin>)test.FocusManager.Invocations["attach"][^1].Arguments[2]!).Value);

        await cut.InvokeAsync(() => twin.OnFocusOutClose($$"""{"event":{{FocusOutJson}},"interactionType":"keyboard"}"""));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The focus-out close failed on purpose.", cut.Instance.Errors[0].Message);
        Assert.Contains(
            await cut.InvokeAsync(() => test.FocusManagerHandle.Invocations["update"].ToList()),
            update => update.Arguments[0] is string json && json.Contains("\"answered\":1", StringComparison.Ordinal));
    }

    private IRenderedComponent<RecordingErrorBoundary> Render(PopoverSpec spec) =>
        test.Context.Render<RecordingErrorBoundary>(p => p.AddChildContent(builder => PopoverTree.Build(builder, spec)));
}
