using Iodine.Headless.Blazor.Interop;
using Bunit;

namespace Iodine.Headless.Blazor.Tests.Components;

// The navigation-menu module's reports as C# handles them: a consumer callback that throws inside one, the click
// activation's hold of the Trigger's interactions options, and a controlled value that changes between two items.
/// <summary>L2 port titles for the handling of the module's reports.</summary>
public sealed class NavigationMenuReportTests : IDisposable
{
    private static readonly TimeSpan s_reportWait = TimeSpan.FromSeconds(2);

    private readonly NavigationMenuTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    // F4: Base UI runs onValueChange inside the activation's handler, so a throw propagates; here the activation is a
    // report whose task nobody observed, and the consumer's exception was lost on both render modes.
    [Fact(DisplayName = "port: an OnValueChange that throws on a hover switch reaches the renderer's error handling")]
    [Trait("Requirement", "NAV-EVT-01")]
    [Trait("Requirement", "NAV-PTR-18")]
    public async Task A_throw_on_a_hover_switch_reaches_the_renderer()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render(p => p.Add(x => x.DefaultValue, "item-1").Add(x => x.ThrowOnChange, true));
        Task<Exception> unhandled = test.Context.Renderer.UnhandledException;

        await NavigationMenuTestContext.ActivateAsync(cut, "trigger-item-2", "trigger-hover");

        Assert.Same(unhandled, await Task.WhenAny(unhandled, Task.Delay(s_reportWait, Xunit.TestContext.Current.CancellationToken)));
        Assert.Equal("The consumer's OnValueChange threw.", (await unhandled).Message);
    }

    [Fact(DisplayName = "port: an OnValueChange that throws on a focus-out close reaches the renderer's error handling")]
    [Trait("Requirement", "NAV-EVT-01")]
    [Trait("Requirement", "NAV-FOC-10")]
    public async Task A_throw_on_a_focus_out_reaches_the_renderer()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render(p => p.Add(x => x.DefaultValue, "item-1").Add(x => x.ThrowOnChange, true));
        Task<Exception> unhandled = test.Context.Renderer.UnhandledException;

        await NavigationMenuTestContext.FocusOutAsync(cut, "trigger-item-1");

        Assert.Same(unhandled, await Task.WhenAny(unhandled, Task.Delay(s_reportWait, Xunit.TestContext.Current.CancellationToken)));
        Assert.Equal("The consumer's OnValueChange threw.", (await unhandled).Message);
    }

    // F5, review B1 (NavigationMenuTrigger.tsx:729-735, useClick.ts:94-123): Base UI's click role runs after the activation
    // and reads `toggle` from the render before the click. On WebAssembly the activation renders the switch inside the
    // click's dispatch, so the Trigger's interactions options must not change before the click role has run. The release
    // waited on a Task.Yield continuation, which lands after the dispatch only as long as the runtime schedules it on a
    // 0 ms timer; a dispatcher that runs it sooner, as this one does, sends the switched-to trigger's toggle early.
    [Fact(DisplayName = "port: a click activation inside its dispatch holds the trigger's interactions options however the dispatcher runs continuations")]
    [Trait("Requirement", "NAV-PTR-05")]
    [Trait("Requirement", "NAV-PTR-18")]
    public async Task A_click_activation_inside_its_dispatch_holds_the_interactions_options()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render();
        await test.PressAsync(cut, "trigger-item-1", open: true);
        string second = cut.Find("[data-testid=\"trigger-item-2\"]").Id!;
        // ADR 04 Amendments 2026-12-02 (NAV-PTR-05, NAV-PTR-07): the toggle no longer crosses; the module reads whether the
        // trigger is active as the click begins, so no option the activation could change reaches the click role early.
        string before = test.LastTriggerOptions(second);
        Assert.Contains("\"toggleActive\":true", before, StringComparison.Ordinal);
        Assert.DoesNotContain("\"toggle\":", before, StringComparison.Ordinal);

        await NavigationMenuTestContext.ActivateAsync(cut, "trigger-item-2", "trigger-press", eventJson: NavigationMenuTestContext.Click, dispatching: true);
        await cut.InvokeAsync(() => { });
        await Task.Delay(50, Xunit.TestContext.Current.CancellationToken);
        await cut.InvokeAsync(() => { });

        Assert.Equal("true", cut.Find("[data-testid=\"trigger-item-2\"]").GetAttribute("aria-expanded"));
        Assert.Equal(before, test.LastTriggerOptions(second));

        // The module's report that the click's dispatch ended, from its 0 ms timer, releases the hold.
        NavigationMenuTwin twin = NavigationMenuTestContext.TriggerOf(cut, "trigger-item-2").ModuleTwin;
        await cut.InvokeAsync(() => twin.OnDispatchEnd("{}"));

        Assert.Equal(before, test.LastTriggerOptions(second));
    }

    // On Server the activation is a report C# runs after the click's whole dispatch: nothing is held.
    [Fact(DisplayName = "port: a click activation reported after its dispatch sends the trigger's interactions options at once")]
    [Trait("Requirement", "NAV-PTR-05")]
    public async Task A_click_activation_reported_after_its_dispatch_holds_nothing()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render();
        await test.PressAsync(cut, "trigger-item-1", open: true);
        string second = cut.Find("[data-testid=\"trigger-item-2\"]").Id!;

        string before = test.LastTriggerOptions(second);

        await NavigationMenuTestContext.ActivateAsync(cut, "trigger-item-2", "trigger-press", eventJson: NavigationMenuTestContext.Click);

        Assert.Equal("true", cut.Find("[data-testid=\"trigger-item-2\"]").GetAttribute("aria-expanded"));
        Assert.Contains("\"toggleActive\":true", test.LastTriggerOptions(second), StringComparison.Ordinal);
        Assert.Equal(before, test.LastTriggerOptions(second));
    }

    // F8; NavigationMenuRoot.tsx:198-200: `viewportInert` resets on every value change, a switch between two items included.
    [Fact(DisplayName = "port: a controlled value that changes from one item to another clears viewportInert")]
    [Trait("Requirement", "NAV-STA-09")]
    [Trait("Requirement", "NAV-STA-01")]
    public async Task A_controlled_switch_clears_viewport_inert()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render(p => p.Add(x => x.Controlled, true).Add(x => x.Value, "item-1"));
        NavigationMenuViewport viewport = cut.FindComponents<NavigationMenuViewport>().Single().Instance;
        await cut.InvokeAsync(() => viewport.ModuleTwin.OnViewportInertChange("{\"inert\":true}"));
        NavigationMenuStore store = cut.Instance.Root!.Store;
        Assert.True(store.State.ViewportInert);

        await cut.Instance.SetValueAsync("item-2");

        Assert.Equal("true", cut.Find("[data-testid=\"trigger-item-2\"]").GetAttribute("aria-expanded"));
        Assert.False(store.State.ViewportInert);
    }
}
