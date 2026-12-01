using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

// Family tests use the project's root namespace (tests/Iodine.Headless.Tests.Components/CONTEXT.md).
namespace Iodine.Headless.Tests.Components;

/// <summary>
/// L2: <c>MenuItem.test.tsx</c>'s titles over <see cref="MenuItemHost"/> (MNU-STR-07, EDGE-03, API-34, API-35, API-39,
/// PTR-15, EVT-15). A press is the item's C# <c>onclick</c>; the closing titles read the root's recorded change.
/// </summary>
public sealed class MenuItemTests : BunitContext
{
    public MenuItemTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddIodineHeadless();
    }

    [Fact(DisplayName = "throws when rendered outside Menu.Root")]
    [Trait("Requirement", "MNU-STR-07")]
    [Trait("Requirement", "MNU-EDGE-03")]
    public void Throws_when_rendered_outside_the_root()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Render<MenuItemHost>(p => p.Add(x => x.Outside, true)));

        Assert.Equal("Iodine: The `MenuRoot` context is missing. Menu parts must be placed within `<MenuRoot>`.", error.Message);
    }

    [Fact(DisplayName = "calls the onClick handler when clicked")]
    [Trait("Requirement", "MNU-API-39")]
    [Trait("Requirement", "MNU-PTR-15")]
    [Trait("Requirement", "MNU-EVT-15")]
    public void Calls_the_onclick_handler_when_clicked()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>();

        Item(cut).Click();

        Assert.Equal(1, cut.Instance.Clicks);
    }

    [Fact(DisplayName = "does not close the menu when onClick prevents Base UI handler")]
    [Trait("Requirement", "MNU-API-39")]
    [Trait("Requirement", "MNU-PTR-15")]
    [Trait("Requirement", "MNU-EVT-15")]
    public void Does_not_close_the_menu_when_onclick_prevents_the_part_handler()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>(p => p.Add(x => x.PreventOnClick, true));

        Item(cut).Click();

        Assert.Equal(1, cut.Instance.Clicks);
        Assert.Empty(cut.Instance.OpenChanges);
        Assert.Equal("true", cut.Find("[data-testid=trigger]").GetAttribute("aria-expanded"));
    }

    [Fact(DisplayName = "allows onMouseDown to call preventBaseUIHandler")]
    [Trait("Requirement", "MNU-API-39")]
    [Trait("Requirement", "MNU-EVT-15")]
    public void Allows_onmousedown_to_call_prevent_part_handler()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>(p => p.Add(x => x.PreventOnMouseDown, true));

        Exception? error = Record.Exception(() => Item(cut).MouseDown());

        Assert.Null(error);
    }

    [Fact(DisplayName = "closes the menu when the item is clicked by default")]
    [Trait("Requirement", "MNU-API-34")]
    [Trait("Requirement", "MNU-PTR-15")]
    public void Closes_the_menu_when_the_item_is_clicked_by_default()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>();

        Item(cut).Click();

        Assert.Equal(["False:ItemPress"], cut.Instance.OpenChanges);
        Assert.Equal("false", cut.Find("[data-testid=trigger]").GetAttribute("aria-expanded"));
    }

    [Fact(DisplayName = "when `closeOnClick=false` does not close the menu when the item is clicked")]
    [Trait("Requirement", "MNU-API-34")]
    [Trait("Requirement", "MNU-PTR-15")]
    public void Does_not_close_the_menu_with_close_on_click_false()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>(p => p.Add(x => x.CloseOnClick, false));

        Item(cut).Click();

        Assert.Empty(cut.Instance.OpenChanges);
        Assert.Equal("true", cut.Find("[data-testid=trigger]").GetAttribute("aria-expanded"));
    }

    [Fact(DisplayName = "can be focused but not interacted with when disabled")]
    [Trait("Requirement", "MNU-API-35")]
    public void Can_be_focused_but_not_interacted_with_when_disabled()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>(p => p.Add(x => x.Disabled, true));
        IElement item = Item(cut);

        // Focusable when disabled: no `disabled` attribute, `aria-disabled` instead (the focus itself is the L4 title's).
        Assert.False(item.HasAttribute("disabled"));
        Assert.Equal("true", item.GetAttribute("aria-disabled"));

        item.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        // Issue 87: a disabled item declines the consumer's keyup and adds no keyup of its own, so none reaches C#.
        Assert.False(item.HasAttribute("blazor:onkeyup"));
        item.Click();

        Assert.Equal((0, 0, 0), (cut.Instance.KeyDowns, cut.Instance.KeyUps, cut.Instance.Clicks));
        Assert.Empty(cut.Instance.OpenChanges);
    }

    // MNU-PTR-15, MNU-DIS-07 (useMenuItemCommonProps.ts:103; MenuPositioner.tsx:261): Base UI closes the tree inside the
    // click and the closed Positioner is inert, so no later click reaches an item. On Server a second click the browser
    // already sent reaches the still-mounted item after C#'s close (the Menu audit's F1, 2026-12-01).
    [Fact(DisplayName = "port: a click on an item of a menu an earlier click closed runs neither the consumer's handler nor a second close")]
    [Trait("Requirement", "MNU-PTR-15")]
    [Trait("Requirement", "MNU-DIS-07")]
    public void A_click_after_the_close_is_ignored()
    {
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>();

        Item(cut).Click(new MouseEventArgs { Detail = 1 });
        Assert.Equal("false", cut.Find("[data-testid=trigger]").GetAttribute("aria-expanded"));
        Item(cut).Click(new MouseEventArgs { Detail = 2 });

        Assert.Equal(1, cut.Instance.Clicks);
        Assert.Equal(["False:ItemPress"], cut.Instance.OpenChanges);
    }

    // Base UI's events are serial: a second click reaches an item only after the first one's handler and close have run. A
    // consumer handler that awaits keeps the first activation running in C# while the second click arrives.
    [Fact(DisplayName = "port: a click that arrives while an earlier click's handler still runs waits for it and then finds the menu closed")]
    [Trait("Requirement", "MNU-PTR-15")]
    [Trait("Requirement", "MNU-DIS-07")]
    public async Task A_click_during_an_earlier_activation_is_ignored()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IRenderedComponent<MenuItemHost> cut = Render<MenuItemHost>(p => p.Add(x => x.PendingClick, pending));

        Task first = Item(cut).ClickAsync(new MouseEventArgs { Detail = 1 });
        Task second = Item(cut).ClickAsync(new MouseEventArgs { Detail = 2 });
        await cut.InvokeAsync(pending.SetResult);
        await Task.WhenAll(first, second);

        Assert.Equal(1, cut.Instance.Clicks);
        Assert.Equal(["False:ItemPress"], cut.Instance.OpenChanges);
    }

    private static IElement Item(IRenderedComponent<MenuItemHost> cut) => cut.Find("#item");
}
