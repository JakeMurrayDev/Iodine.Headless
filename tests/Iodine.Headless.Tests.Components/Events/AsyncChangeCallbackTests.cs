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

    [Fact(DisplayName = "port: a Cancel() in the synchronous part of an asynchronous OnPressedChange stops the press")]
    [Trait("Requirement", "TGL-EVT-04")]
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

    [Fact(DisplayName = "port: a Cancel() in the synchronous part of an asynchronous OnOpenChange stops a close press")]
    [Trait("Requirement", "POP-EVT-03")]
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
