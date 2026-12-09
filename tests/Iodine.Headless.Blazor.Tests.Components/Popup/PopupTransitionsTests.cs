using Bunit;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The transitions plumbing at L2 on the popup host (TRN-API-04, TRN-STA-06, TRN-EVT-03, TRN-ANI-18; PSH-STA-44/45): the
/// test popup attaches its <c>transitions</c> handle, and each test reports what the module reports when no animation runs,
/// through the twin's own invokable methods. popupConformanceTests' titles verbatim where the clause is the store's.
/// </summary>
public sealed class PopupTransitionsTests : IDisposable
{
    private const string ModulePath = "./_content/Iodine.Headless.Blazor/js/transitions.js";

    private const string PopupSelector = "[data-testid=\"popup\"]";

    private readonly PopupTestContext test = new();
    private readonly BunitJSModuleInterop handle;
    private TestPopupRoot<string>? root;

    public PopupTransitionsTests()
    {
        BunitJSModuleInterop module = test.Context.JSInterop.SetupModule(ModulePath);
        handle = module.SetupModule("attach", _ => true);
        handle.SetupVoid("update", _ => true).SetVoidResult();
        handle.SetupVoid("dispose", _ => true).SetVoidResult();
        handle.SetupVoid("resync", _ => true).SetVoidResult();
    }

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Theory(DisplayName = "is not called on mount when closed")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Requirement", "TRN-EVT-03")]
    public async Task Is_not_called_on_mount_when_closed(bool keepMounted)
    {
        List<bool> calls = [];
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = false, ["onOpenChangeComplete"] = (Action<bool>)calls.Add, ["keepMounted"] = keepMounted });

        Assert.Empty(calls);

        // The callback is wired: the first completion it receives is the open's, once the popup opens.
        await cut.Instance.SetAsync("open", true);
        await ReportCompletionAsync(cut, open: true);
        Assert.Equal([true], calls);
    }

    [Fact(DisplayName = "is called on close when there is no exit animation")]
    [Trait("Requirement", "TRN-API-04")]
    [Trait("Requirement", "PSH-STA-45")]
    public async Task Is_called_on_close_when_there_is_no_exit_animation()
    {
        List<bool> calls = [];
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = true, ["onOpenChangeComplete"] = (Action<bool>)calls.Add });
        await ReportCompletionAsync(cut, open: true);

        await cut.Instance.SetAsync("open", false);
        await ReportCompletionAsync(cut, open: false);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=\"popup\"]")));
        Assert.Equal([true, false], calls);
        Assert.False(root!.Store.Popup.Mounted);
        Assert.Null(root.Store.Popup.ActiveTriggerId);
        Assert.Null(root.Store.Popup.TransitionStatus);
    }

    [Fact(DisplayName = "port: the status becomes ending in the write that closes, reaches the transitions handle, and mirrors its reports")]
    [Trait("Requirement", "TRN-STA-06")]
    [Trait("Requirement", "PSH-STA-44")]
    public async Task The_status_becomes_ending_in_the_write_that_closes_and_mirrors_the_reports()
    {
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = true });
        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnStatusChange("""{"status":"idle","mounted":true}"""));
        Assert.Equal(TransitionStatus.Idle, root!.Store.Popup.TransitionStatus);

        await cut.Instance.SetAsync("open", false);

        Assert.True(root.Store.Popup.Mounted);
        Assert.Equal(TransitionStatus.Ending, root.Store.Popup.DerivedTransitionStatus);
        cut.WaitForAssertion(() => Assert.Contains(handle.Invocations["update"], invocation => ((string)invocation.Arguments[0]!).Contains("\"status\":\"ending\"", StringComparison.Ordinal)));
        Assert.True(cut.Find("[data-testid=\"popup\"]").HasAttribute("data-closed"));
    }

    [Fact(DisplayName = "port: an exit completion that arrives after a reopen is ignored")]
    [Trait("Requirement", "TRN-ANI-18")]
    public async Task An_exit_completion_that_arrives_after_a_reopen_is_ignored()
    {
        List<bool> calls = [];
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = true, ["onOpenChangeComplete"] = (Action<bool>)calls.Add });
        await ReportCompletionAsync(cut, open: true);

        await cut.Instance.SetAsync("open", false);
        await cut.Instance.SetAsync("open", true);
        await ReportCompletionAsync(cut, open: false);

        Assert.True(root!.Store.Popup.Mounted);
        Assert.NotEmpty(cut.FindAll("[data-testid=\"popup\"]"));
        Assert.Equal([true], calls);
    }

    // The pre-release audit's popup F3 (ADR 04 Amendments 2026-12-03): on Server the first close's end reaches C# after C#
    // committed a reopen and a second close the page had not applied yet. Base UI aborts the wait per open change
    // (useOpenChangeComplete), so that completion never ends the second close. The revisions are the store's count of
    // effective open changes since its seed: the module stamps what it last heard plus the changes it applied since.
    [Fact(DisplayName = "port: an exit completion that a reopen and a second close overtook leaves the popup mounted until the second exit ends")]
    [Trait("Requirement", "TRN-ANI-18")]
    [Trait("Requirement", "TRN-EVT-01")]
    public async Task An_exit_completion_that_a_reopen_and_a_second_close_overtook_leaves_the_popup_mounted()
    {
        List<bool> calls = [];
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = true, ["onOpenChangeComplete"] = (Action<bool>)calls.Add });
        await ReportCompletionAsync(cut, open: true);
        await cut.Instance.SetAsync("open", false);
        await cut.Instance.SetAsync("open", true);
        await cut.Instance.SetAsync("open", false);

        // The first close's end, stamped when one open change had been applied.
        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":false,"revision":2}"""));

        Assert.True(root!.Store.Popup.Mounted);
        Assert.NotEmpty(cut.FindAll(PopupSelector));
        Assert.Equal([true], calls);
        cut.WaitForAssertion(() => Assert.Contains(handle.Invocations["resync"], invocation => Equals(invocation.Arguments[0], 4)));

        // The second close's own end, under the count C# holds, unmounts.
        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":false,"revision":4}"""));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(PopupSelector)));
        Assert.Equal([true, false], calls);
    }

    [Fact(DisplayName = "port: an enter completion that a close and a reopen overtook does not complete the second open")]
    [Trait("Requirement", "TRN-ANI-18")]
    [Trait("Requirement", "TRN-EVT-02")]
    public async Task An_enter_completion_that_a_close_and_a_reopen_overtook_does_not_complete_the_second_open()
    {
        List<bool> calls = [];
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = false, ["onOpenChangeComplete"] = (Action<bool>)calls.Add });
        await cut.Instance.SetAsync("open", true);
        cut.WaitForAssertion(() => Assert.NotNull(Popup(cut).Transitions));
        await cut.Instance.SetAsync("open", false);
        await cut.Instance.SetAsync("open", true);

        // The first open's end, stamped when one open change had been applied.
        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":true,"revision":1}"""));
        Assert.Empty(calls);

        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":true,"revision":3}"""));
        Assert.Equal([true], calls);
    }

    // PR 502's CI (2026-12-04; ADR 04 Amendments 2026-12-03, the completion revision): on Server a close can reach C# before
    // the completion of the open it ends, since the transitions handle attaches a round trip after the open's batch. Base
    // UI completes the open in the open's commit when nothing animates, or when its animations finish before the close
    // commits (useOpenChangeComplete), so onOpenChangeComplete(true) comes before the close's. A completion stamped with the
    // open's count, one change before C#'s, is the module finishing the open before it applied the close.
    [Fact(DisplayName = "port: an enter completion that only the close overtook completes the open, once, ahead of the close's own completion")]
    [Trait("Requirement", "TRN-ANI-18")]
    [Trait("Requirement", "TRN-EVT-02")]
    public async Task An_enter_completion_that_only_the_close_overtook_completes_the_open()
    {
        List<bool> calls = [];
        IRenderedComponent<PopupTestHost> cut = RenderTree(new() { ["open"] = false, ["onOpenChangeComplete"] = (Action<bool>)calls.Add });
        await cut.Instance.SetAsync("open", true);
        cut.WaitForAssertion(() => Assert.NotNull(Popup(cut).Transitions));
        await cut.Instance.SetAsync("open", false);

        // The open's end, stamped before the module applied the close; a second report of it completes nothing more.
        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":true,"revision":1}"""));
        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":true,"revision":1}"""));
        Assert.Equal([true], calls);

        await cut.InvokeAsync(() => Popup(cut).Transitions!.OnTransitionComplete("""{"open":false,"revision":2}"""));
        cut.WaitForAssertion(() => Assert.Equal([true, false], calls));
    }

    private static TestPopupPopup<string> Popup(IRenderedComponent<PopupTestHost> cut) => cut.FindComponent<TestPopupPopup<string>>().Instance;

    // What the module reports when the side finished with no animation running.
    private static Task ReportCompletionAsync(IRenderedComponent<PopupTestHost> cut, bool open)
    {
        cut.WaitForAssertion(() => Assert.NotNull(Popup(cut).Transitions));
        return cut.InvokeAsync(() => Popup(cut).Transitions!.ReportCompletion(open));
    }

    private IRenderedComponent<PopupTestHost> RenderTree(Dictionary<string, object?> values) => test.Render(
        (builder, host) =>
        {
            builder.OpenComponent<TestPopupRoot<string>>(0);
            if (host.Values.TryGetValue("open", out object? open))
            {
                builder.AddComponentParameter(1, nameof(TestPopupRoot<string>.Open), (bool)open!);
            }

            if (host.Get<Action<bool>>("onOpenChangeComplete") is { } complete)
            {
                builder.AddComponentParameter(2, nameof(TestPopupRoot<string>.OnOpenChangeComplete), EventCallback.Factory.Create(this, complete));
            }

            bool keepMounted = host.Get<bool>("keepMounted");
            builder.AddComponentParameter(3, nameof(TestPopupRoot<string>.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<TestPopupPopup<string>>(0);
                content.AddComponentParameter(1, "data-testid", "popup");
                content.AddComponentParameter(2, nameof(TestPopupPopup<string>.AttachesTransitions), true);
                content.AddComponentParameter(3, nameof(TestPopupPopup<string>.KeepMounted), keepMounted);
                content.CloseComponent();
            }));
            builder.AddComponentReferenceCapture(4, reference => root = (TestPopupRoot<string>)reference);
            builder.CloseComponent();
        },
        values);
}
