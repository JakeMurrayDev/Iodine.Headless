using Iodine.Headless.Interop;
using Bunit;
using Microsoft.JSInterop;

namespace Iodine.Headless.Tests.Components;

// The gates Base UI reads from the commit that mounts the popup's parts (NavigationMenuTrigger.tsx:126-130, 436-447;
// NavigationMenuList.tsx:41-65): which open changes a Trigger's or the floating element's interactions may request.
/// <summary>L2 port titles for the gates on the interactions' open changes.</summary>
public sealed class NavigationMenuGateTests : IDisposable
{
    private readonly NavigationMenuTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    // NAV-DIS-08 (amended 2026-12-01), NAV-PTR-13: Base UI's handleOpenChange returns while `interactionsEnabled` is false,
    // that is while the Root is open and has no Positioner (NavigationMenuTrigger.tsx:128, 438); the List's hover-floating
    // close reaches the same handleOpenChange (NavigationMenuList.tsx:41-52).
    [Fact(DisplayName = "port: an open inline nested Root ignores the hover closes of its trigger and of its Viewport")]
    [Trait("Requirement", "NAV-DIS-08")]
    [Trait("Requirement", "NAV-PTR-13")]
    public async Task An_open_inline_nested_root_ignores_hover_closes()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render(p => p.Add(x => x.Nested, true).Add(x => x.NestedDefaultValue, "nested-1"));
        await test.PressAsync(cut, "trigger-item-1", open: true);
        Assert.Equal("true", Expanded(cut, "nested-trigger-1"));

        await test.HoverAsync(cut, "nested-trigger-1", open: false);
        await FloatingRequestAsync(cut, inline: true, open: false, "trigger-hover");

        Assert.Equal("true", Expanded(cut, "nested-trigger-1"));
        Assert.Empty(cut.Instance.NestedChanges);
        Assert.Equal("true", Expanded(cut, "trigger-item-1"));
    }

    // NAV-PTR-08: Base UI's `!nextOpen && value !== itemValue` (NavigationMenuTrigger.tsx:446-448).
    [Fact(DisplayName = "port: a close a trigger requests while another item is open is ignored")]
    [Trait("Requirement", "NAV-PTR-08")]
    public async Task A_close_from_an_inactive_trigger_is_ignored()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render();
        await test.PressAsync(cut, "trigger-item-1", open: true);

        await test.HoverAsync(cut, "trigger-item-2", open: false);

        Assert.Equal("true", Expanded(cut, "trigger-item-1"));
        Assert.Single(cut.Instance.Changes);
    }

    // The positioned menu keeps its hover close: the gate is the Positioner's absence, not the hover.
    [Fact(DisplayName = "port: a positioned menu still closes on its active trigger's hover close")]
    [Trait("Requirement", "NAV-PTR-08")]
    [Trait("Requirement", "NAV-DIS-04")]
    public async Task A_positioned_menu_closes_on_the_active_triggers_hover_close()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render();
        await test.HoverAsync(cut, "trigger-item-1", open: true);

        await test.HoverAsync(cut, "trigger-item-1", open: false);

        Assert.Equal("false", Expanded(cut, "trigger-item-1"));
        Assert.Equal((null, EventReason.TriggerHover), (cut.Instance.Changes[^1].Value, cut.Instance.Changes[^1].Details.Reason));
    }

    private static string? Expanded(IRenderedComponent<NavigationMenuHarness> cut, string testId) => cut.Find($"[data-testid=\"{testId}\"]").GetAttribute("aria-expanded");

    // The floating role's request, as the interactions module reports a leave of the floating element: the inline
    // Viewport's (`"node":false`) or the Positioner's.
    private Task FloatingRequestAsync(IRenderedComponent<NavigationMenuHarness> cut, bool inline, bool open, string reason)
    {
        string node = inline ? "\"node\":false" : "\"node\":true";
        JSRuntimeInvocation attach = test.Interactions.Invocations["attach"].Last(invocation =>
            invocation.Arguments[1] is string options && options.Contains("\"floating\":{", StringComparison.Ordinal) && options.Contains(node, StringComparison.Ordinal));
        InteractionsTwin twin = ((DotNetObjectReference<InteractionsTwin>)attach.Arguments[2]!).Value;
        string json = $$"""{"open":{{(open ? "true" : "false")}},"reason":"{{reason}}","event":{{NavigationMenuTestContext.MouseEnter}},"triggerId":null}""";
        return cut.InvokeAsync(() => twin.OnRequest(json));
    }
}
