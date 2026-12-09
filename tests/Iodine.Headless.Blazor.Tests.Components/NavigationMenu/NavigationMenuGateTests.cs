using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components;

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

    // ADR 04 Amendments 2026-12-04 (gap 14's last case): the `interactions` module's own closes are answered with the store's
    // result once C# ran them, so a close the page dropped meanwhile is sent only after one the store did not apply. A close the
    // gates ignore is answered as not applied, as a canceled one is; a hover close they let through, as applied.
    [Fact(DisplayName = "port: a close the gates ignore is answered as not applied, and one they let through as applied")]
    [Trait("Requirement", "NAV-PTR-08")]
    [Trait("Requirement", "NAV-DIS-08")]
    [Trait("Requirement", "FLT-PTR-30")]
    public async Task A_close_the_gates_ignore_is_answered_as_not_applied()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render(p => p.Add(x => x.Nested, true).Add(x => x.NestedDefaultValue, "nested-1"));
        await test.PressAsync(cut, "trigger-item-1", open: true);

        Assert.False(await test.HoverAsync(cut, "nested-trigger-1", open: false));
        Assert.False(await FloatingRequestAsync(cut, inline: true, open: false, "trigger-hover"));
        Assert.False(await test.HoverAsync(cut, "trigger-item-2", open: false));
        Assert.Equal("true", Expanded(cut, "trigger-item-1"));

        Assert.True(await test.HoverAsync(cut, "trigger-item-1", open: false));
        Assert.Equal("false", Expanded(cut, "trigger-item-1"));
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

    // F2: Base UI's hover hook is enabled from the commit that mounts the Positioner (`hoverFloatingElement`,
    // NavigationMenuTrigger.tsx:129-130), so it is never off across an open. A Trigger that sends no hover role uninstalls
    // the module's leave handling until it sends one again, a round trip later on Server.
    [Fact(DisplayName = "port: every interactions update a trigger sends from a hover open until it settles keeps its hover role")]
    [Trait("Requirement", "NAV-PTR-08")]
    [Trait("Requirement", "NAV-DIS-04")]
    public async Task Every_update_from_a_hover_open_keeps_the_hover_role()
    {
        IRenderedComponent<NavigationMenuHarness> cut = test.Render();
        string marker = "\"trigger\":{\"triggerId\":\"" + cut.Find("[data-testid=\"trigger-item-1\"]").Id + "\"";
        int before = test.InteractionsHandle.Invocations["update"].Count;

        await test.HoverAsync(cut, "trigger-item-1", open: true);

        string[] updates = test.InteractionsHandle.Invocations["update"]
            .Skip(before)
            .Select(update => update.Arguments[0] as string)
            .OfType<string>()
            .Where(json => json.Contains(marker, StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(updates);
        Assert.All(updates, json => Assert.Contains("\"hover\":{", json, StringComparison.Ordinal));
    }

    // F3: Base UI's ref sets the Positioner's element in the commit that mounts it, before any effect
    // (NavigationMenuRoot.tsx:96-101), so that commit already enables the List's dismissal (NavigationMenuList.tsx:43, 54). A
    // probe in the Popup reads the session's options while it renders, before any after-render of the open, which on Server
    // runs a round trip after the render. (`aria-controls` in the same window is the L4 Server titles': bUnit runs the
    // after-renders of the batch that mounts the popup before the batch that makes the trigger active, which Server does not.)
    [Fact(DisplayName = "port: the render that mounts the Positioner enables the dismissal")]
    [Trait("Requirement", "NAV-STA-08")]
    [Trait("Requirement", "NAV-DIS-08")]
    public async Task The_render_that_mounts_the_positioner_enables_the_dismissal()
    {
        string? sessionAtRender = null;
        RenderFragment probe = builder =>
        {
            builder.OpenComponent<RenderProbe>(0);
            builder.AddComponentParameter(1, nameof(RenderProbe.OnRender), (Action)(() => sessionAtRender ??= test.LastSessionOptions()));
            builder.CloseComponent();
        };
        IRenderedComponent<NavigationMenuHarness> cut = test.Render(p => p.Add(x => x.PopupContent, probe));

        await test.PressAsync(cut, "trigger-item-1", open: true);

        Assert.Contains("\"open\":true", sessionAtRender, StringComparison.Ordinal);
        Assert.Contains("\"dismiss\":{", sessionAtRender, StringComparison.Ordinal);
    }

    private static string? Expanded(IRenderedComponent<NavigationMenuHarness> cut, string testId) => cut.Find($"[data-testid=\"{testId}\"]").GetAttribute("aria-expanded");

    // The floating role's request, as the interactions module reports a leave of the floating element: the inline
    // Viewport's (`"node":false`) or the Positioner's.
    private Task<bool?> FloatingRequestAsync(IRenderedComponent<NavigationMenuHarness> cut, bool inline, bool open, string reason)
    {
        string node = inline ? "\"node\":false" : "\"node\":true";
        JSRuntimeInvocation attach = test.Interactions.Invocations["attach"].Last(invocation =>
            invocation.Arguments[1] is string options && options.Contains("\"floating\":{", StringComparison.Ordinal) && options.Contains(node, StringComparison.Ordinal));
        InteractionsTwin twin = ((DotNetObjectReference<InteractionsTwin>)attach.Arguments[2]!).Value;
        string json = $$"""{"open":{{(open ? "true" : "false")}},"reason":"{{reason}}","event":{{NavigationMenuTestContext.MouseEnter}},"triggerId":null}""";
        return cut.InvokeAsync(() => twin.OnRequest(json));
    }

    /// <summary>Runs a callback at each parameter set, while its parent renders.</summary>
    private sealed class RenderProbe : ComponentBase
    {
        [Parameter]
        public Action? OnRender { get; set; }

        /// <inheritdoc />
        protected override void OnParametersSet() => OnRender?.Invoke();
    }
}
