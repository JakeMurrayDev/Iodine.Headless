using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

// The namespace is the project's root: a namespace named after a family would hide the part's type.
namespace Iodine.Headless.Blazor.Tests.Components;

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
    private readonly ComboboxTestContext comboboxes = new();

    /// <inheritdoc />
    public void Dispose()
    {
        toggles.Dispose();
        checkboxes.Dispose();
        popovers.Dispose();
        comboboxes.Dispose();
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

    // The re-review of the audit's fixes, item 1: a value state a component that is not a part holds (Combobox's input value,
    // in its store) still routes its callback's rest to the root, as the input's Observe did before the fixes. A typed change
    // is the input module's report, outside any part's dispatch. A coverage title (ADR 11 Amendments 2026-11-19): the base
    // awaited the whole callback, so its failure reached the root there too; red with the store's states unowned, the
    // branch's state before the re-review ("Assert.Single() Failure: The collection was empty").
    [Fact(DisplayName = "port: the failure of an OnInputValueChange's rest after the input module's report reaches the combobox's error boundary")]
    [Trait("Requirement", "ADR16-8")]
    [Trait("Requirement", "EVD-ALG-03")]
    [Trait("Coverage", "audit-2026-12-01")]
    public async Task The_failure_of_an_OnInputValueChanges_rest_after_the_input_modules_report_reaches_the_comboboxs_error_boundary()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<RecordingErrorBoundary> cut = comboboxes.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<ComboboxHarness>(h => h.Add(x => x.RootParameters, new Dictionary<string, object?>
            {
                [nameof(ComboboxRoot<string>.OnInputValueChange)] = EventCallback.Factory.Create<ValueChangeEventArgs<string>>(this, async (ValueChangeEventArgs<string> _) =>
                {
                    await pending.Task;
                    throw new InvalidOperationException("The input value change's rest failed on purpose.");
                }),
            })));

        await comboboxes.TypeAsync(cut.FindComponent<ComboboxHarness>(), "a");
        Assert.Empty(cut.Instance.Errors);

        pending.SetResult();
        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The input value change's rest failed on purpose.", cut.Instance.Errors[0].Message);
    }

    // The re-review, item 2: a part's dispatch whose handler chain and whose callbacks' rests both fail reports both in one
    // dispatch, because an error boundary disposes its subtree, the part included, at the first exception it receives.
    [Fact(DisplayName = "port: when the consumer's onclick rest and the OnPressedChange's rest both fail, the boundary receives one error carrying both")]
    [Trait("Requirement", "ADR16-8")]
    [Trait("Requirement", "RND-EVT-02")]
    public async Task When_the_consumers_onclick_rest_and_the_OnPressedChanges_rest_both_fail_the_boundary_receives_one_error_carrying_both()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<RecordingErrorBoundary> cut = toggles.Context.Render<RecordingErrorBoundary>(p => p
            .AddChildContent<Toggle>(t => t
                .Add(x => x.DefaultPressed, false)
                .Add(x => x.OnPressedChange, async (ValueChangeEventArgs<bool> _) =>
                {
                    await pending.Task;
                    throw new InvalidOperationException("The pressed change's rest failed on purpose.");
                })
                .AddUnmatched("onclick", EventCallback.Factory.Create<MouseEventArgs>(this, async (MouseEventArgs _) =>
                {
                    await pending.Task;
                    throw new InvalidOperationException("The consumer's onclick rest failed on purpose.");
                }))));

        Task click = cut.Find("button").ClickAsync(new MouseEventArgs());
        Assert.Equal("true", cut.Find("button").GetAttribute("aria-pressed"));
        pending.SetResult();
        await click;

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        AggregateException both = Assert.IsAssignableFrom<AggregateException>(cut.Instance.Errors[0]);
        Assert.Equal(
            ["The consumer's onclick rest failed on purpose.", "The pressed change's rest failed on purpose."],
            both.InnerExceptions.Select(error => error.Message));
        Assert.False(toggles.Context.Renderer.UnhandledException.IsCompleted);
    }

    // The re-review, item 3: when the part that owns a request is gone by the time its callback's rest fails (removed with
    // its subtree), the failure is logged as an unhandled error, as Base UI's unhandled rejection is reported; it neither
    // ends the circuit through the renderer's unhandled path nor vanishes, and the boundary above stays as it is.
    [Fact(DisplayName = "port: the failure of a callback's rest after its part is gone is logged as an unhandled error, and no boundary or circuit ends")]
    [Trait("Requirement", "ADR16-8")]
    public async Task The_failure_of_a_callbacks_rest_after_its_part_is_gone_is_logged_as_an_unhandled_error()
    {
        RecordingLoggerFactory logs = new();
        checkboxes.Context.Services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(logs);
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Exception> unhandled = checkboxes.Context.Renderer.UnhandledException;
        IRenderedComponent<OwnerBoundaryHosts> cut = checkboxes.Context.Render<OwnerBoundaryHosts>(p => p
            .Add(x => x.Checkbox, true)
            .Add(x => x.OnCheckedChange, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("The checked change's rest failed after its part was gone.");
            }));
        Assert.Equal("run", await checkboxes.DecideToggleAsync(cut));

        cut.Render(p => p.Add(x => x.Checkbox, false));
        Assert.Empty(cut.FindAll("[role=checkbox]"));
        pending.SetResult();

        cut.WaitForAssertion(() => Assert.Contains(logs.Entries, entry => entry.Exception?.Message == "The checked change's rest failed after its part was gone."), TimeSpan.FromSeconds(5));
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, logs.Entries.Single(entry => entry.Exception is not null).Level);
        Assert.Empty(cut.Instance.Outer!.Errors);
        Assert.False(unhandled.IsCompleted);
    }

    // The re-review, item 4: a popup root owns its open state's requests. The failure of an open callback's rest that no
    // part's dispatch observes goes to the root's error boundary, not to that of the earliest part reading the store (a
    // trigger behind a boundary of its own).
    [Fact(DisplayName = "port: the failure of an OnOpenChange's rest outside a part's dispatch reaches the root's boundary, not the trigger's")]
    [Trait("Requirement", "ADR16-8")]
    [Trait("Requirement", "EVD-ALG-04")]
    public async Task The_failure_of_an_OnOpenChanges_rest_outside_a_parts_dispatch_reaches_the_roots_boundary_not_the_triggers()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<OwnerBoundaryHosts> cut = popovers.Context.Render<OwnerBoundaryHosts>(p => p
            .Add(x => x.Popover, true)
            .Add(x => x.OnOpenChange, EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(this, async (ValueChangeEventArgs<bool> _) =>
            {
                await pending.Task;
                throw new InvalidOperationException("The open change's rest failed on purpose.");
            })));
        PopoverRoot<int> root = cut.Instance.PopoverRoot!;

        await cut.InvokeAsync(() =>
        {
            Task<bool> request = root.Store.RequestOpenAsync(false, new OpenChangeEventDetails(EventReason.ImperativeAction));
        });
        pending.SetResult();

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Outer!.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change's rest failed on purpose.", cut.Instance.Outer!.Errors[0].Message);
        Assert.Empty(cut.Instance.Inner!.Errors);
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
