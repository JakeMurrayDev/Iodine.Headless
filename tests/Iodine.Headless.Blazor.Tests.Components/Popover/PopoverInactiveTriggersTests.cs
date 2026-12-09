using AngleSharp.Dom;
using Bunit;

// Family tests use the project's root namespace (tests/Iodine.Headless.Blazor.Tests.Components/CONTEXT.md).
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2: <c>PopoverRoot.detached-triggers.test.tsx</c>'s "does not re-render inactive triggers" (POP-EDGE-09; 2026-12-02,
/// untested citations). Three detached triggers share a handle; the third's class function counts its renders, as Base
/// UI's render callback does. A press, a hover and a session request are the interactions module's reports
/// (<see cref="PopoverTestContext"/>); the DOM each title also asserts runs at L4 (popover.spec.ts).
/// </summary>
public sealed class PopoverInactiveTriggersTests : IDisposable
{
    private readonly PopoverTestContext test = new();

    private int inactiveRenders;

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "when a click opens and closes the popup")]
    [Trait("Requirement", "POP-EDGE-09")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task When_a_click_opens_and_closes_the_popup()
    {
        IRenderedComponent<PopupTestHost> cut = Render(new PopoverSpec());

        for (int round = 0; round < 2; round++)
        {
            await test.PressAsync(cut, "trigger-1", open: true);
            ExpectOpenedBy(cut, "trigger-1");
            await test.PressAsync(cut, "trigger-1", open: false);
            await ExpectClosedAsync(cut, "trigger-1");
        }

        Assert.Equal(0, inactiveRenders);
    }

    [Fact(DisplayName = "when a touch press opens and closes the popup")]
    [Trait("Requirement", "POP-EDGE-09")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task When_a_touch_press_opens_and_closes_the_popup()
    {
        IRenderedComponent<PopupTestHost> cut = Render(new PopoverSpec());

        for (int round = 0; round < 2; round++)
        {
            await test.PressAsync(cut, "trigger-1", open: true, pointerType: "touch");
            ExpectOpenedBy(cut, "trigger-1");
            await test.PressAsync(cut, "trigger-1", open: false, pointerType: "touch");
            await ExpectClosedAsync(cut, "trigger-1");
        }

        Assert.Equal(0, inactiveRenders);
    }

    [Fact(DisplayName = "when a modal popup closes from Popover.Close")]
    [Trait("Requirement", "POP-EDGE-09")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task When_a_modal_popup_closes_from_Popover_Close()
    {
        IRenderedComponent<PopupTestHost> cut = Render(new PopoverSpec { Modal = true, CloseInside = true });

        for (int round = 0; round < 2; round++)
        {
            await test.PressAsync(cut, "trigger-1", open: true);
            ExpectOpenedBy(cut, "trigger-1");
            await cut.Find("[data-testid=\"close\"]").ClickAsync(new());
            await ExpectClosedAsync(cut, "trigger-1");
        }

        Assert.Equal(0, inactiveRenders);
    }

    [Fact(DisplayName = "when the popup moves to another trigger")]
    [Trait("Requirement", "POP-EDGE-09")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task When_the_popup_moves_to_another_trigger()
    {
        IRenderedComponent<PopupTestHost> cut = Render(new PopoverSpec());

        await test.PressAsync(cut, "trigger-1", open: true);
        ExpectOpenedBy(cut, "trigger-1");
        await test.PressAsync(cut, "trigger-2", open: true);
        ExpectOpenedBy(cut, "trigger-2");
        Assert.Equal("false", Trigger(cut, "trigger-1").GetAttribute("aria-expanded"));
        Assert.False(Trigger(cut, "trigger-1").HasAttribute("data-pressed"));
        Assert.True(Trigger(cut, "trigger-2").HasAttribute("data-pressed"));
        Assert.Null(Trigger(cut, "trigger-1").PreviousElementSibling);
        Assert.True(Trigger(cut, "trigger-2").PreviousElementSibling?.HasAttribute("data-base-ui-focus-guard"));
        Assert.True(Trigger(cut, "trigger-2").NextElementSibling?.HasAttribute("data-base-ui-focus-guard"));
        await test.PressAsync(cut, "trigger-2", open: false);
        await ExpectClosedAsync(cut, "trigger-2");

        Assert.Equal(0, inactiveRenders);
    }

    [Fact(DisplayName = "when a hover opens the popup")]
    [Trait("Requirement", "POP-EDGE-09")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task When_a_hover_opens_the_popup()
    {
        PopoverHandle<int> handle = new();
        IRenderedComponent<PopupTestHost> cut = Render(new PopoverSpec { Handle = handle, OpenOnHover = true });

        for (int round = 0; round < 2; round++)
        {
            await test.HoverAsync(cut, "trigger-1", open: true);
            ExpectOpenedBy(cut, "trigger-1");
            await test.HoverAsync(cut, "trigger-1", open: false);
            await cut.InvokeAsync(() => handle.CloseAsync());
            await ExpectClosedAsync(cut, "trigger-1");
        }

        Assert.Equal(0, inactiveRenders);
    }

    [Fact(DisplayName = "when a press takes over a hover-opened popup")]
    [Trait("Requirement", "POP-EDGE-09")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task When_a_press_takes_over_a_hover_opened_popup()
    {
        PopoverHandle<int> handle = new();
        IRenderedComponent<PopupTestHost> cut = Render(new PopoverSpec { Handle = handle, OpenOnHover = true });

        await test.HoverAsync(cut, "trigger-1", open: true);
        ExpectOpenedBy(cut, "trigger-1");
        // A press inside the patient-click window keeps it open and changes the open reason.
        await test.PressAsync(cut, "trigger-1", open: true);
        Assert.True(Trigger(cut, "trigger-1").HasAttribute("data-pressed"));
        await test.HoverAsync(cut, "trigger-1", open: false);
        await cut.InvokeAsync(() => handle.CloseAsync());
        await ExpectClosedAsync(cut, "trigger-1");

        Assert.Equal(0, inactiveRenders);
    }

    private static IElement Trigger(IRenderedComponent<PopupTestHost> cut, string id) => cut.Find($"[data-testid=\"{id}\"]");

    private static void ExpectOpenedBy(IRenderedComponent<PopupTestHost> cut, string triggerId)
    {
        Assert.NotEmpty(cut.FindAll("[data-testid=\"popup\"]"));
        Assert.Equal("true", Trigger(cut, triggerId).GetAttribute("aria-expanded"));
    }

    private static async Task ExpectClosedAsync(IRenderedComponent<PopupTestHost> cut, string triggerId)
    {
        await PopoverTestContext.CompleteTransitionAsync<int>(cut, opened: false);
        Assert.Empty(cut.FindAll("[data-testid=\"popup\"]"));
        Assert.Equal("false", Trigger(cut, triggerId).GetAttribute("aria-expanded"));
    }

    // Base UI's renderPopover: the counter starts after the first render.
    private IRenderedComponent<PopupTestHost> Render(PopoverSpec spec)
    {
        PopoverSpec detached = spec with
        {
            DetachedTriggers = true,
            Handle = spec.Handle ?? new PopoverHandle<int>(),
            Triggers = 3,
            TriggerClassAt = index => index == 3 ? _ => { inactiveRenders++; return null; } : null,
        };
        IRenderedComponent<PopupTestHost> cut = test.Render((builder, _) => PopoverTree.Build(builder, detached));
        inactiveRenders = 0;
        return cut;
    }
}
