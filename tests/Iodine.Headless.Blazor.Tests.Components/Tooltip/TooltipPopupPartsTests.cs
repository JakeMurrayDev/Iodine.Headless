using Microsoft.JSInterop;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

// The namespace is the project's root: a namespace named after the family would hide the parts' types.
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The Portal, Positioner, Popup and Arrow at L2 (TooltipPortal.test.tsx, TooltipPositioner.test.tsx, TooltipPopup.test.tsx,
/// TooltipArrow.test.tsx): the misuse errors, the portal's mounting, the positioner's defaults and inert style, the popup's
/// children and the arrow's attributes.
/// </summary>
public sealed class TooltipPopupPartsTests : IDisposable
{
    private readonly TooltipTestContext host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "throws a descriptive error when rendered outside <Tooltip.Root>")]
    [Trait("Requirement", "TIP-EDGE-02")]
    [Trait("Requirement", "TIP-STR-05")]
    [Trait("Requirement", "TIP-STR-08")]
    public void Throws_a_descriptive_error_when_rendered_outside_the_root()
    {
        const string message = "Iodine: `TooltipRootContext` is missing. Tooltip parts must be placed within `<TooltipRoot>`.";

        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => host.Context.Render<TooltipPositioner>()).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => host.Context.Render<TooltipPortal>()).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => host.Context.Render<TooltipPopup>()).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => host.Context.Render<TooltipArrow>()).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => host.Context.Render<TooltipViewport>()).Message);
    }

    [Fact(DisplayName = "throws a descriptive error when rendered outside <Tooltip.Portal>")]
    [Trait("Requirement", "TIP-EDGE-03")]
    [Trait("Requirement", "TIP-STR-04")]
    public void Throws_a_descriptive_error_when_rendered_outside_the_portal()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => RenderOpen(builder =>
        {
            builder.OpenComponent<TooltipPositioner>(0);
            builder.CloseComponent();
        }));

        Assert.Equal("Iodine: `<TooltipPortal>` is missing.", error.Message);
    }

    [Fact(DisplayName = "throws a descriptive error when rendered outside <Tooltip.Positioner>")]
    [Trait("Requirement", "TIP-EDGE-04")]
    [Trait("Requirement", "TIP-STR-06")]
    [Trait("Requirement", "TIP-STR-07")]
    [Trait("Requirement", "TIP-STR-08")]
    public void Throws_a_descriptive_error_when_rendered_outside_the_positioner()
    {
        const string message = "Iodine: `TooltipPositionerContext` is missing. `TooltipPositioner` parts must be placed within `<TooltipPositioner>`.";

        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => RenderOpen(builder =>
        {
            builder.OpenComponent<TooltipPopup>(0);
            builder.CloseComponent();
        })).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => RenderOpen(builder =>
        {
            builder.OpenComponent<TooltipArrow>(0);
            builder.CloseComponent();
        })).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => RenderOpen(builder =>
        {
            builder.OpenComponent<TooltipViewport>(0);
            builder.CloseComponent();
        })).Message);
    }

    [Fact(DisplayName = "should render the children")]
    [Trait("Requirement", "TIP-STR-06")]
    public void Should_render_the_children()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.DefaultOpen, true));

        Assert.Contains("Content", cut.Find("[data-testid=\"popup\"]").TextContent, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "unmounts the closed popup by default")]
    [Trait("Requirement", "TIP-API-21")]
    [Trait("Requirement", "TIP-DOM-06")]
    [Trait("Requirement", "TIP-STA-17")]
    public async Task Unmounts_the_closed_popup_by_default()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.DefaultOpen, true));
        Assert.NotNull(cut.Find("[data-base-ui-portal]"));

        await cut.InvokeAsync(() => cut.Instance.Root!.CloseAsync());
        await cut.InvokeAsync(cut.Instance.Root!.Unmount);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-base-ui-portal]")));
        Assert.Empty(cut.FindAll("[data-testid=\"positioner\"]"));
    }

    [Fact(DisplayName = "renders the closed popup as hidden instead of unmounting it")]
    [Trait("Requirement", "TIP-API-21")]
    [Trait("Requirement", "TIP-DOM-06")]
    [Trait("Requirement", "TIP-DOM-07")]
    public void Renders_the_closed_popup_as_hidden_instead_of_unmounting_it()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.KeepMounted, true));

        AngleSharp.Dom.IElement positioner = cut.Find("[data-testid=\"positioner\"]");
        Assert.True(positioner.HasAttribute("hidden"));
        Assert.True(positioner.HasAttribute("data-closed"));
        Assert.True(cut.Find("[data-testid=\"popup\"]").HasAttribute("data-closed"));
        Assert.Equal(string.Empty, cut.Find("[data-base-ui-portal]").GetAttribute("data-base-ui-portal"));
    }

    [Fact(DisplayName = "port: the positioner renders role presentation, Tooltip's default side, and sends Tooltip's paddings")]
    [Trait("Requirement", "TIP-POS-01")]
    [Trait("Requirement", "TIP-ARIA-04")]
    [Trait("Requirement", "TIP-DOM-08")]
    public void The_positioner_renders_Tooltips_defaults()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.DefaultOpen, true));

        AngleSharp.Dom.IElement positioner = cut.Find("[data-testid=\"positioner\"]");
        Assert.Equal("presentation", positioner.GetAttribute("role"));
        Assert.Equal("top", positioner.GetAttribute("data-side"));
        Assert.Equal("center", positioner.GetAttribute("data-align"));
        Assert.True(positioner.HasAttribute("data-open"));
        Assert.False(positioner.HasAttribute("hidden"));
        // An open Positioner's one pointer-events declaration before attach is the unpositioned one (G5 of PR 168).
        Assert.Equal(1, positioner.GetAttribute("style")!.Split("pointer-events").Length - 1);
        JsonElement options = PositioningOptions();
        Assert.Equal("top", options.GetProperty("side").GetString());
        Assert.Equal(5, options.GetProperty("collisionPadding").GetDouble());
        Assert.Equal(5, options.GetProperty("arrowPadding").GetDouble());
        Assert.Equal("trigger", options.GetProperty("triggerId").GetString());
        Assert.Equal(cut.Instance.Root!.Store.SessionToken, options.GetProperty("sessionToken").GetString());
    }

    [Theory(DisplayName = "port: the positioner of an open popup that cannot be hovered renders pointer-events: none ahead of the consumer's style")]
    [InlineData(true, TooltipTrackCursorAxis.None, true)]
    [InlineData(false, TooltipTrackCursorAxis.Both, true)]
    [InlineData(false, TooltipTrackCursorAxis.X, false)]
    [Trait("Requirement", "TIP-DOM-07")]
    [Trait("Requirement", "TIP-API-10")]
    [Trait("Requirement", "TIP-API-11")]
    public void The_positioner_of_an_unhoverable_popup_renders_pointer_events_none(bool disableHoverablePopup, TooltipTrackCursorAxis axis, bool inert)
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.DefaultOpen, true).Add(x => x.DisableHoverablePopup, disableHoverablePopup).Add(x => x.TrackCursorAxis, axis));

        // The unpositioned Positioner's declaration comes first (G5 of PR 168), the Tooltip's own after it.
        string style = cut.Find("[data-testid=\"positioner\"]").GetAttribute("style")!;
        Assert.Equal(inert ? 2 : 1, style.Split("pointer-events: none").Length - 1);
        Assert.Equal(inert, PositioningOptions().TryGetProperty("style", out JsonElement sent) && sent.GetString()!.StartsWith("pointer-events: none;", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "is hidden from assistive technology and mirrors the resolved side")]
    [Trait("Requirement", "TIP-ARIA-03")]
    [Trait("Requirement", "TIP-DOM-15")]
    [Trait("Requirement", "TIP-STA-13")]
    public void Is_hidden_from_assistive_technology_and_mirrors_the_resolved_side()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.DefaultOpen, true));

        AngleSharp.Dom.IElement arrow = cut.Find("[data-testid=\"arrow\"]");
        Assert.Equal("true", arrow.GetAttribute("aria-hidden"));
        Assert.True(arrow.HasAttribute("data-open"));
        Assert.Equal("top", arrow.GetAttribute("data-side"));
        Assert.Contains("position: absolute", arrow.GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal(arrow.Id, PositioningOptions().GetProperty("arrowId").GetString());
    }

    // TIP-ANI-02's TRN-DOM-05 clause (ADR 04 Amendments 2026-10-28, gap 13 of M4 track 5): C# renders `transition: none`
    // while starting until the transitions handle attaches; from attach the module writes it into its own band.
    [Fact(DisplayName = "port: the popup renders transition: none while starting, and its transitions handle writes it from attach")]
    [Trait("Requirement", "TIP-ANI-02")]
    public async Task The_popup_renders_transition_none_while_starting_and_hands_it_to_its_transitions_handle()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>();

        await cut.InvokeAsync(() => cut.Instance.Root!.Store.RequestOpenAsync(true, new OpenChangeEventDetails(EventReason.TriggerHover)));

        Assert.Contains("transition: none", cut.Find("[data-testid=\"popup\"]").GetAttribute("style") ?? string.Empty, StringComparison.Ordinal);
        JSRuntimeInvocation attach = host.Context.JSInterop.Invocations.Last(invocation => invocation.Identifier == "attach" && invocation.Arguments.Count > 1 && invocation.Arguments[1] is string json && json.Contains("\"openSelector\"", StringComparison.Ordinal));
        Assert.True(JsonDocument.Parse((string)attach.Arguments[1]!).RootElement.GetProperty("disableTransitionWhileStarting").GetBoolean());
    }

    // Issue 147 as chosen by the user 2026-10-29 ((B1) with issue 148, ADR 04 Amendments 2026-10-29): the
    // PreventUnmountOnClose() call announces the retained close through the transitions module's export, addressed by the
    // element, ahead of any render the consumer's callback makes; a close the callback then cancels sends the reset.
    [Fact(DisplayName = "port: the PreventUnmountOnClose() call announces the retained close to the transitions module before any render")]
    [Trait("Requirement", "TIP-EVT-04")]
    public async Task The_call_announces_the_retained_close_before_any_render()
    {
        List<bool> announcedAtCall = [];
        IRenderedComponent<TooltipBasicHost>? cut = null;
        cut = host.Context.Render<TooltipBasicHost>(p => p
            .Add(x => x.DefaultOpen, true)
            .Add(x => x.OnOpenChange, (ValueChangeEventArgs<bool> args) =>
            {
                if (!args.Value)
                {
                    ((OpenChangeEventDetails)args.Details).PreventUnmountOnClose();
                    announcedAtCall.Add(RetainExitAnnouncements().SequenceEqual([true]) && cut!.Find("[data-testid=\"popup\"]").HasAttribute("data-open"));
                }
            }));
        cut.WaitForAssertion(() => Assert.Contains(host.Context.JSInterop.Invocations, invocation => invocation.Identifier == "attach" && invocation.Arguments.Count > 1 && invocation.Arguments[1] is string json && json.Contains("\"openSelector\"", StringComparison.Ordinal)));

        await cut.InvokeAsync(() => cut.Instance.Root!.Store.RequestOpenAsync(false, new OpenChangeEventDetails(EventReason.TriggerHover)));

        Assert.Equal([true], announcedAtCall);
        Assert.Equal([true], RetainExitAnnouncements());
    }

    [Fact(DisplayName = "port: a retained close the callback then cancels sends the announcement's reset")]
    [Trait("Requirement", "TIP-EVT-04")]
    public async Task A_canceled_retained_close_sends_the_reset()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p
            .Add(x => x.DefaultOpen, true)
            .Add(x => x.OnOpenChange, (ValueChangeEventArgs<bool> args) =>
            {
                if (!args.Value)
                {
                    ((OpenChangeEventDetails)args.Details).PreventUnmountOnClose();
                    args.Details.Cancel();
                }
            }));
        cut.WaitForAssertion(() => Assert.Contains(host.Context.JSInterop.Invocations, invocation => invocation.Identifier == "attach" && invocation.Arguments.Count > 1 && invocation.Arguments[1] is string json && json.Contains("\"openSelector\"", StringComparison.Ordinal)));

        await cut.InvokeAsync(() => cut.Instance.Root!.Store.RequestOpenAsync(false, new OpenChangeEventDetails(EventReason.TriggerHover)));

        Assert.True(cut.Instance.Root!.Store.IsOpen);
        Assert.Equal([true, false], RetainExitAnnouncements());
    }

    // The held runtime is a test double, not interop: the analyzer reads its members as JS interop calls.
#pragma warning disable BL0016

    // Issue 213 (the shape PR 183 fixed in Menu's item indicator): a render during the popup's pending transitions attach
    // awaited it and sent nothing, so what only an update carries waited for the next render. The open state is not lost:
    // the module reads it from the element through the open selector.
    [Fact(DisplayName = "port: a style change while the popup's transitions handle attaches reaches the module once it attaches")]
    [Trait("Requirement", "TIP-ANI-02")]
    public async Task A_style_change_while_the_popups_handle_attaches_reaches_the_module()
    {
        BunitJSModuleInterop handle = SetUpTransitions();
        HeldAttachRuntime runtime = new(host.Context.JSInterop.JSRuntime, "transitions.js", dispatcher: () => host.Context.Renderer.Dispatcher);
        host.Context.Services.AddSingleton<IJSRuntime>(runtime);
        string style = "color: red";
        RenderFragment content = builder =>
        {
            builder.OpenComponent<TooltipPortal>(0);
            builder.AddAttribute(1, nameof(TooltipPortal.ChildContent), (RenderFragment)(portal =>
            {
                portal.OpenComponent<TooltipPositioner>(0);
                portal.AddAttribute(1, nameof(TooltipPositioner.ChildContent), (RenderFragment)(positioner =>
                {
                    positioner.OpenComponent<TooltipPopup>(0);
                    positioner.AddAttribute(1, "style", style);
                    positioner.CloseComponent();
                }));
                portal.CloseComponent();
            }));
            builder.CloseComponent();
        };
        IRenderedComponent<TooltipRoot<NoPayload>> cut = host.Context.Render<TooltipRoot<NoPayload>>(p => p.Add(x => x.DefaultOpen, true).Add(x => x.ChildContent, content));
        await runtime.WaitForHeldAttachAsync(options => options.Contains("color: red", StringComparison.Ordinal));

        style = "color: blue";
        cut.Render(p => p.Add(x => x.ChildContent, content));
        runtime.Release();

        Assert.True(await HeldAttachRuntime.SentUpdateAsync(host.Context.Renderer.Dispatcher, handle, options => options.Contains("color: blue", StringComparison.Ordinal)));
    }

    private BunitJSModuleInterop SetUpTransitions()
    {
        BunitJSModuleInterop transitions = host.Context.JSInterop.SetupModule("./_content/Iodine.Headless.Blazor/js/transitions.js");
        BunitJSModuleInterop handle = transitions.SetupModule("attach", _ => true);
        handle.SetupVoid("update", _ => true).SetVoidResult();
        return handle;
    }

#pragma warning restore BL0016

    private bool[] RetainExitAnnouncements() =>
        [.. host.Context.JSInterop.Invocations.Where(invocation => invocation.Identifier == "retainExit").Select(invocation => (bool)invocation.Arguments[1]!)];

    private JsonElement PositioningOptions()
    {
        JSRuntimeInvocation attach = host.Context.JSInterop.Invocations.Last(invocation => invocation.Identifier == "attach" && invocation.Arguments.Count > 1 && invocation.Arguments[1] is string json && json.Contains("\"collisionPadding\"", StringComparison.Ordinal));
        string last = (string)attach.Arguments[1]!;
        foreach (JSRuntimeInvocation update in host.Context.JSInterop.Invocations.Where(invocation => invocation.Identifier == "update" && invocation.Arguments.Count > 0 && invocation.Arguments[0] is string json && json.Contains("\"collisionPadding\"", StringComparison.Ordinal)))
        {
            last = (string)update.Arguments[0]!;
        }

        return JsonDocument.Parse(last).RootElement;
    }

    [Fact(DisplayName = "port: a portal and a positioner without child content keep one cascade across parameter sets")]
    [Trait("Requirement", "TIP-STR-04")]
    [Trait("Requirement", "TIP-STR-05")]
    public void A_portal_and_a_positioner_without_child_content_keep_one_cascade()
    {
        // Each part renders its own cascade as its ChildContent, which a parameter set that does not supply ChildContent
        // leaves in place; the count attribute makes every root render a parameter set of both parts.
        int count = 0;
        RenderFragment content = builder =>
        {
            builder.OpenComponent<TooltipPortal>(0);
            builder.AddAttribute(1, "data-count", count);
            builder.AddAttribute(2, nameof(TooltipPortal.ChildContent), (RenderFragment)(portal =>
            {
                portal.OpenComponent<TooltipPositioner>(0);
                portal.AddAttribute(1, "data-count", count);
                portal.CloseComponent();
            }));
            builder.CloseComponent();
            builder.OpenComponent<TooltipPortal>(3);
            builder.AddAttribute(4, "data-count", count);
            builder.CloseComponent();
        };
        IRenderedComponent<TooltipRoot<NoPayload>> cut = RenderOpen(content);

        for (count = 1; count <= 2; count++)
        {
            cut.Render(p => p.Add(x => x.ChildContent, content));
        }

        Assert.Equal(2, cut.FindComponents<CascadingValue<TooltipPortalContext>>().Count);
        Assert.Single(cut.FindComponents<CascadingValue<TooltipPositionerContext>>());
    }

    private IRenderedComponent<TooltipRoot<NoPayload>> RenderOpen(RenderFragment content) =>
        host.Context.Render<TooltipRoot<NoPayload>>(p => p.Add(x => x.DefaultOpen, true).Add(x => x.ChildContent, content));

    // Issue 417, the handover at attach (ADR 04 Amendments 2026-10-18, "the value C# rendered is frozen"): after the
    // popup's transitions handle attached, a re-render keeps the style C# rendered and sends the consumer's new style through
    // the module only, so Blazor never rewrites the attribute the modules own. Red on main: the first render after the
    // attach is this one, and main rendered its newly computed style there, so the consumer's change rewrote the attribute.
    [Fact(DisplayName = "port: after the popup's handover a consumer style change keeps the style C# rendered (issue 417)")]
    [Trait("Requirement", "TIP-ANI-02")]
    public void After_the_handover_a_consumer_style_change_keeps_the_rendered_style()
    {
        IRenderedComponent<TooltipBasicHost> cut = host.Context.Render<TooltipBasicHost>(p => p.Add(x => x.DefaultOpen, true).Add(x => x.PopupStyle, "color: red"));
        Assert.Equal("color: red", cut.Find("[data-testid=\"popup\"]").GetAttribute("style"));

        cut.Render(p => p.Add(x => x.PopupStyle, "color: blue"));

        Assert.Equal("color: red", cut.Find("[data-testid=\"popup\"]").GetAttribute("style"));
    }
}
