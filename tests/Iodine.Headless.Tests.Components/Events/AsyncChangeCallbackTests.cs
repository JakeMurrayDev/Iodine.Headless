using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

// The namespace is the project's root: a namespace named after a family would hide the part's type.
namespace Iodine.Headless.Tests.Components;

/// <summary>
/// Asynchronous consumer change callbacks (EVD-ALG-03/04, ADR 05 §2 as amended 2026-12-01: ADR 04 §3 applied to change
/// callbacks, an orchestrator decision under the owner's delegation). Base UI's <c>onValueChange</c> and
/// <c>onOpenChange</c> are synchronous: the part reads <c>details.isCanceled</c> as soon as the callback returns and commits
/// at once (<c>toggle/Toggle.tsx:82-103</c>, <c>utils/popups/popupStoreUtils.ts</c>), so a <c>cancel()</c> after an
/// <c>await</c> is ignored. The port reads the cancel after the synchronous part of the callback, commits without waiting
/// for the rest, and still surfaces the rest's failure.
/// </summary>
public sealed class AsyncChangeCallbackTests : IDisposable
{
    private readonly ToggleTestContext toggles = new();
    private readonly CheckboxTestContext checkboxes = new();
    private readonly PopoverTestContext popovers = new();

    /// <inheritdoc />
    public void Dispose()
    {
        toggles.Dispose();
        checkboxes.Dispose();
        popovers.Dispose();
    }

    [Fact(DisplayName = "port: an OnPressedChange still awaiting its task does not hold the toggle's press")]
    [Trait("Requirement", "TGL-PTR-01")]
    [Trait("Requirement", "EVD-ALG-03")]
    public async Task An_OnPressedChange_still_awaiting_its_task_does_not_hold_the_toggles_press()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<Toggle> cut = toggles.Context.Render<Toggle>(p => p
            .Add(x => x.DefaultPressed, false)
            .Add(x => x.OnPressedChange, async (ValueChangeEventArgs<bool> _) => await pending.Task));

        Task click = cut.Find("button").ClickAsync(new MouseEventArgs());

        Assert.Equal("true", cut.Find("button").GetAttribute("aria-pressed"));
        Assert.False(click.IsCompleted);
        pending.SetResult();
        await click;
        Assert.Equal("true", cut.Find("button").GetAttribute("aria-pressed"));
    }

    [Fact(DisplayName = "port: a Cancel() after the OnPressedChange's first await does not stop the press")]
    [Trait("Requirement", "TGL-EVT-04")]
    [Trait("Requirement", "EVD-ALG-03")]
    public async Task A_cancel_after_the_OnPressedChanges_first_await_does_not_stop_the_press()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<Toggle> cut = toggles.Context.Render<Toggle>(p => p
            .Add(x => x.DefaultPressed, false)
            .Add(x => x.OnPressedChange, async (ValueChangeEventArgs<bool> args) =>
            {
                await pending.Task;
                args.Details.Cancel();
            }));

        Task click = cut.Find("button").ClickAsync(new MouseEventArgs());
        pending.SetResult();
        await click;

        Assert.Equal("true", cut.Find("button").GetAttribute("aria-pressed"));
    }

    // A guard of the cancel the base already honoured (a coverage title): red with a planted fault that ignores the cancel.
    [Fact(DisplayName = "port: a Cancel() in the synchronous part of an asynchronous OnPressedChange stops the press")]
    [Trait("Requirement", "TGL-EVT-04")]
    [Trait("Coverage", "audit-2026-12-01")]
    public async Task A_cancel_in_the_synchronous_part_of_an_asynchronous_OnPressedChange_stops_the_press()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<Toggle> cut = toggles.Context.Render<Toggle>(p => p
            .Add(x => x.DefaultPressed, false)
            .Add(x => x.OnPressedChange, async (ValueChangeEventArgs<bool> args) =>
            {
                args.Details.Cancel();
                await pending.Task;
            }));

        Task click = cut.Find("button").ClickAsync(new MouseEventArgs());
        Assert.Equal("false", cut.Find("button").GetAttribute("aria-pressed"));
        pending.SetResult();
        await click;

        Assert.Equal("false", cut.Find("button").GetAttribute("aria-pressed"));
    }

    [Fact(DisplayName = "port: an asynchronous PressedChanged does not hold the toggle's commit")]
    [Trait("Requirement", "TGL-STA-03")]
    public async Task An_asynchronous_PressedChanged_does_not_hold_the_toggles_commit()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<Toggle> cut = toggles.Context.Render<Toggle>(p => p
            .Add(x => x.DefaultPressed, false)
            .Add(x => x.PressedChanged, async (bool _) => await pending.Task));

        Task click = cut.Find("button").ClickAsync(new MouseEventArgs());

        Assert.Equal("true", cut.Find("button").GetAttribute("aria-pressed"));
        pending.SetResult();
        await click;
    }

    [Fact(DisplayName = "port: the failure of an OnPressedChange's rest reaches the renderer after the press")]
    [Trait("Requirement", "ADR16-8")]
    public async Task The_failure_of_an_OnPressedChanges_rest_reaches_the_renderer_after_the_press()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Exception> unhandled = toggles.Context.Renderer.UnhandledException;
        IRenderedComponent<Toggle> cut = toggles.Context.Render<Toggle>(p => p
            .Add(x => x.DefaultPressed, false)
            .Add(x => x.OnPressedChange, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("The callback's rest failed on purpose.");
            }));

        Task click = cut.Find("button").ClickAsync(new MouseEventArgs());
        Assert.Equal("true", cut.Find("button").GetAttribute("aria-pressed"));
        Assert.False(unhandled.IsCompleted);

        pending.SetResult();
        await click;
        Exception error = await unhandled.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("The callback's rest failed on purpose.", error.Message);
    }

    [Fact(DisplayName = "port: a Cancel() after the OnCheckedChange's first await does not stop the module's toggle")]
    [Trait("Requirement", "CHK-EVT-04")]
    [Trait("Requirement", "EVD-ALG-03")]
    public async Task A_cancel_after_the_OnCheckedChanges_first_await_does_not_stop_the_modules_toggle()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<CheckboxRoot> cut = checkboxes.Context.Render<CheckboxRoot>(p => p
            .Add(x => x.OnCheckedChange, async (ValueChangeEventArgs<bool> args) =>
            {
                await pending.Task;
                args.Details.Cancel();
            }));

        // The WebAssembly decision inside the input's click: the request completes with the callback's synchronous part,
        // so the module keeps the toggle and the box is checked before the callback's rest runs.
        Assert.Equal("run", await checkboxes.DecideToggleAsync(cut));
        Assert.Equal("true", cut.Find("[role=checkbox]").GetAttribute("aria-checked"));

        pending.SetResult();
        await cut.InvokeAsync(() => pending.Task);
        Assert.Equal("true", cut.Find("[role=checkbox]").GetAttribute("aria-checked"));
    }

    [Fact(DisplayName = "port: a Cancel() in the synchronous part of an asynchronous OnCheckedChange refuses the module's toggle")]
    [Trait("Requirement", "CHK-EVT-04")]
    public async Task A_cancel_in_the_synchronous_part_of_an_asynchronous_OnCheckedChange_refuses_the_modules_toggle()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<CheckboxRoot> cut = checkboxes.Context.Render<CheckboxRoot>(p => p
            .Add(x => x.OnCheckedChange, async (ValueChangeEventArgs<bool> args) =>
            {
                args.Details.Cancel();
                await pending.Task;
            }));

        Assert.Equal("stop", await checkboxes.DecideToggleAsync(cut));
        Assert.Equal("false", cut.Find("[role=checkbox]").GetAttribute("aria-checked"));
        pending.SetResult();
    }

    [Fact(DisplayName = "port: a close press whose OnOpenChange is still awaiting closes the popover at the click")]
    [Trait("Requirement", "POP-EVT-03")]
    [Trait("Requirement", "EVD-ALG-04")]
    public async Task A_close_press_whose_OnOpenChange_is_still_awaiting_closes_the_popover_at_the_click()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<PopupTestHost> cut = RenderPopover(pending, cancelAfterAwait: false, cancelFirst: false);
        Assert.Equal("true", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));

        Task click = cut.Find("[data-testid=\"close\"]").ClickAsync(new());

        Assert.Equal("false", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
        Assert.False(click.IsCompleted);
        pending.SetResult();
        await click;
    }

    [Fact(DisplayName = "port: a Cancel() after the OnOpenChange's first await does not stop a close press")]
    [Trait("Requirement", "POP-EVT-03")]
    public async Task A_cancel_after_the_OnOpenChanges_first_await_does_not_stop_a_close_press()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<PopupTestHost> cut = RenderPopover(pending, cancelAfterAwait: true, cancelFirst: false);

        Task click = cut.Find("[data-testid=\"close\"]").ClickAsync(new());
        pending.SetResult();
        await click;

        Assert.Equal("false", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
    }

    // A guard of the cancel the base already honoured (a coverage title): red with a planted fault that ignores the cancel.
    [Fact(DisplayName = "port: a Cancel() in the synchronous part of an asynchronous OnOpenChange stops a close press")]
    [Trait("Requirement", "POP-EVT-03")]
    [Trait("Coverage", "audit-2026-12-01")]
    public async Task A_cancel_in_the_synchronous_part_of_an_asynchronous_OnOpenChange_stops_a_close_press()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<PopupTestHost> cut = RenderPopover(pending, cancelAfterAwait: false, cancelFirst: true);

        Task click = cut.Find("[data-testid=\"close\"]").ClickAsync(new());
        pending.SetResult();
        await click;

        Assert.Equal("true", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
    }

    [Fact(DisplayName = "port: an outside press the module reports whose OnOpenChange is still awaiting closes the popover at once")]
    [Trait("Requirement", "POP-EVT-03")]
    [Trait("Requirement", "EVD-ALG-04")]
    public async Task An_outside_press_the_module_reports_whose_OnOpenChange_is_still_awaiting_closes_the_popover_at_once()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<PopupTestHost> cut = RenderPopover(pending, cancelAfterAwait: true, cancelFirst: false);

        Task report = popovers.SessionRequestAsync(cut, open: false, "outside-press");

        Assert.Equal("false", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
        pending.SetResult();
        await report;
        Assert.Equal("false", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
    }

    [Fact(DisplayName = "port: the failure of an OnOpenChange's rest after a module's report reaches the renderer")]
    [Trait("Requirement", "ADR16-8")]
    public async Task The_failure_of_an_OnOpenChanges_rest_after_a_modules_report_reaches_the_renderer()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Exception> unhandled = popovers.Context.Renderer.UnhandledException;
        IRenderedComponent<PopupTestHost> cut = popovers.Render((builder, host) => PopoverTree.Build(builder, new PopoverSpec
        {
            DefaultOpen = true,
            DefaultTriggerId = "trigger-1",
            OnOpenChange = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(host, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("The open change's rest failed on purpose.");
            }),
        }));

        Task report = popovers.SessionRequestAsync(cut, open: false, "outside-press");
        Assert.Equal("false", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
        pending.SetResult();
        await report;

        Exception error = await unhandled.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("The open change's rest failed on purpose.", error.Message);
    }

    // The review of the audit's fixes, item 2: a request a module's decision or report starts runs outside any part's event
    // dispatch, so the callback's rest is unscoped. Before the fixes it faulted the request, which the part's own Observe
    // routed to DispatchExceptionAsync; it must still reach the part's error boundary, not end the circuit or vanish.
    [Fact(DisplayName = "port: the failure of an OnCheckedChange's rest after the module's toggle decision reaches the checkbox's error boundary")]
    [Trait("Requirement", "ADR16-8")]
    [Trait("Requirement", "CHK-EVT-04")]
    public async Task The_failure_of_an_OnCheckedChanges_rest_after_the_modules_toggle_decision_reaches_the_checkboxs_error_boundary()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<RecordingErrorBoundary> cut = checkboxes.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<CheckboxRoot>(c => c.Add(x => x.OnCheckedChange, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("The checked change's rest failed on purpose.");
            })));

        Assert.Equal("run", await checkboxes.DecideToggleAsync(cut));
        Assert.Equal("true", cut.Find("[role=checkbox]").GetAttribute("aria-checked"));
        Assert.Empty(cut.Instance.Errors);

        pending.SetResult();
        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The checked change's rest failed on purpose.", cut.Instance.Errors[0].Message);
    }

    // The review of the audit's fixes, item 1: a renderer's dispatcher runs work inline on the calling thread when it is idle
    // (the reviewer's probe), so a handler of circuit A that pokes circuit B (a singleton notifier) runs B's request inside
    // A's dispatch. B's callback's rest is B's: its failure reaches B's renderer, never A's, and A's click does not wait for it.
    [Fact(DisplayName = "port: a request another circuit's handler runs inline hands its callback's rest to its own circuit, not the handler's")]
    [Trait("Requirement", "EVD-ALG-04")]
    [Trait("Requirement", "ADR16-8")]
    public async Task A_request_another_circuits_handler_runs_inline_hands_its_callbacks_rest_to_its_own_circuit()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<PopupTestHost> circuitB = popovers.Render((builder, host) => PopoverTree.Build(builder, new PopoverSpec
        {
            DefaultOpen = true,
            DefaultTriggerId = "trigger-1",
            OnOpenChange = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(host, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("Circuit B's open change failed on purpose.");
            }),
        }));
        PopoverRoot<int> rootB = circuitB.FindComponent<PopoverRoot<int>>().Instance;
        Task<Exception> unhandledA = toggles.Context.Renderer.UnhandledException;
        Task<Exception> unhandledB = popovers.Context.Renderer.UnhandledException;
        IRenderedComponent<Toggle> circuitA = toggles.Context.Render<Toggle>(p => p
            .Add(x => x.DefaultPressed, false)
            .AddUnmatched("onclick", EventCallback.Factory.Create<MouseEventArgs>(this, (MouseEventArgs e) =>
            {
                // A singleton notifier: circuit A's handler pokes circuit B's dispatcher, which is idle and runs it inline.
                Task notified = popovers.Context.Renderer.Dispatcher.InvokeAsync(() =>
                {
                    Task<bool> request = rootB.Store.RequestOpenAsync(false, new OpenChangeEventDetails(EventReason.ImperativeAction));
                });
            })));

        Task click = circuitA.Find("button").ClickAsync(new MouseEventArgs());
        Assert.Equal("false", circuitB.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));
        Assert.True(click.IsCompleted);

        pending.SetResult();
        Exception error = await unhandledB.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("Circuit B's open change failed on purpose.", error.Message);
        Assert.False(unhandledA.IsCompleted);
        await click;
    }

    // The review, item 3: a popup open change that a module's report starts returns once it has committed. Its callers'
    // follow-ups (Menu's CloseTreeAsync closing menu after menu, PopupStore clearing the active trigger, Combobox's
    // close-from-inside notice) neither wait for the consumer's rest nor are skipped when the rest fails.
    [Fact(DisplayName = "port: a popup open change started outside a part's dispatch returns at its commit, before the callback's rest")]
    [Trait("Requirement", "POP-EVT-03")]
    [Trait("Requirement", "EVD-ALG-04")]
    public async Task A_popup_open_change_started_outside_a_parts_dispatch_returns_at_its_commit()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<PopupTestHost> cut = popovers.Render((builder, host) => PopoverTree.Build(builder, new PopoverSpec
        {
            DefaultOpen = true,
            DefaultTriggerId = "trigger-1",
            OnOpenChange = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(host, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("The open change's rest failed on purpose.");
            }),
        }));
        PopoverRoot<int> root = cut.FindComponent<PopoverRoot<int>>().Instance;
        Task<bool>? request = null;

        // A statement lambda: the dispatcher must not wait for the request, whose completion is what the title asserts.
        await cut.InvokeAsync(() =>
        {
            request = root.Store.RequestOpenAsync(false, new OpenChangeEventDetails(EventReason.OutsidePress));
        });

        Assert.True(request!.IsCompletedSuccessfully);
        Assert.True(await request);
        Assert.Equal("false", cut.Find("[data-testid=\"trigger-1\"]").GetAttribute("aria-expanded"));

        pending.SetResult();
        await cut.InvokeAsync(() => pending.Task);
        Assert.True(request.IsCompletedSuccessfully);
    }

    private IRenderedComponent<PopupTestHost> RenderPopover(TaskCompletionSource pending, bool cancelAfterAwait, bool cancelFirst) =>
        popovers.Render((builder, host) => PopoverTree.Build(builder, new PopoverSpec
        {
            DefaultOpen = true,
            DefaultTriggerId = "trigger-1",
            CloseInside = true,
            OnOpenChange = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(host, async (ValueChangeEventArgs<bool> args) =>
            {
                if (cancelFirst)
                {
                    args.Details.Cancel();
                }

                await pending.Task;
                if (cancelAfterAwait)
                {
                    args.Details.Cancel();
                }
            }),
        }));
}
