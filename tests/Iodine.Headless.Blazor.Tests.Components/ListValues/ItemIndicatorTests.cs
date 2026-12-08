using AngleSharp.Dom;
using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The item indicator behaviour at L2 (RND-API-12, DOM-50, DOM-51, ARIA-01, ANI-01, ANI-02) on the test-only indicator, with
/// SelectItemIndicator.test.tsx's and ComboboxItemIndicator.test.tsx's titles (the families are incidental, ADR 13
/// Amendments 2026-10-22; the shells re-run them). The <c>transitions</c> module is faked: its exit report is driven here,
/// and <c>data-ending-style</c> is the module's to write, so C# never renders it.
/// </summary>
public sealed class ItemIndicatorTests : IDisposable
{
    private const string TransitionsModulePath = "./_content/Iodine.Headless.Blazor/js/transitions.js";

    private readonly BunitContext context = new();
    private readonly BunitJSModuleInterop transitions;
    private readonly BunitJSModuleInterop handle;

    public ItemIndicatorTests()
    {
        context.Services.AddIodineHeadlessBlazor();
        transitions = context.JSInterop.SetupModule(TransitionsModulePath);
        handle = transitions.SetupModule("attach", _ => true);
        handle.SetupVoid("update", _ => true).SetVoidResult();
        handle.SetupVoid("dispose", _ => true).SetVoidResult();
    }

    /// <inheritdoc />
    public void Dispose() => context.Dispose();

    [Fact(DisplayName = "mounts only while selected when keepMounted is false")]
    [Trait("Requirement", "RND-ANI-01")]
    [Trait("Requirement", "RND-ARIA-01")]
    [Trait("Requirement", "RND-DOM-51")]
    public async Task Mounts_only_while_selected_when_keepMounted_is_false()
    {
        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, false));
        Assert.Empty(cut.FindAll("span"));

        cut.Render(p => p.Add(x => x.Selected, true));

        IElement indicator = cut.Find("span");
        Assert.True(indicator.HasAttribute("data-selected"));
        Assert.Equal("true", indicator.GetAttribute("aria-hidden"));
        Assert.False(indicator.HasAttribute("selected"));

        cut.Render(p => p.Add(x => x.Selected, false));
        await CompleteExitAsync(cut);
        Assert.Empty(cut.FindAll("span"));

        cut.Render(p => p.Add(x => x.Selected, true));
        Assert.True(cut.Find("span").HasAttribute("data-selected"));
    }

    [Fact(DisplayName = "preserves the kept-mounted element across selection changes")]
    [Trait("Requirement", "RND-ANI-02")]
    [Trait("Requirement", "RND-API-12")]
    public async Task Preserves_the_kept_mounted_element_across_selection_changes()
    {
        // bUnit's element wrappers are not stable across renders; the renderer's element reference is, per element instance.
        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, false).Add(x => x.KeepMounted, true));
        string? indicator = cut.Instance.Element?.Id;
        Assert.NotNull(indicator);
        Assert.False(cut.Find("span").HasAttribute("data-selected"));

        cut.Render(p => p.Add(x => x.Selected, true));
        Assert.Equal(indicator, cut.Instance.Element?.Id);
        Assert.True(cut.Find("span").HasAttribute("data-selected"));

        cut.Render(p => p.Add(x => x.Selected, false));
        await CompleteExitAsync(cut);
        Assert.Equal(indicator, cut.Instance.Element?.Id);
        Assert.False(cut.Find("span").HasAttribute("data-selected"));
        Assert.False(cut.Find("span").HasAttribute("data-ending-style"));

        cut.Render(p => p.Add(x => x.Selected, true));
        Assert.Equal(indicator, cut.Instance.Element?.Id);
        Assert.True(cut.Find("span").HasAttribute("data-selected"));
    }

    [Fact(DisplayName = "updates a mounted indicator when its item becomes unselected")]
    [Trait("Requirement", "RND-DOM-51")]
    public void Updates_a_mounted_indicator_when_its_item_becomes_unselected()
    {
        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, true).Add(x => x.KeepMounted, true));
        Assert.True(cut.Find("span").HasAttribute("data-selected"));

        cut.Render(p => p.Add(x => x.Selected, false));

        Assert.False(cut.Find("span").HasAttribute("data-selected"));
    }

    // RND-DOM-50 (Test: none upstream): the default content is a heavy check mark, which ChildContent replaces.
    [Fact(DisplayName = "port: the indicator renders a check mark by default, and its child content instead when given")]
    [Trait("Requirement", "RND-DOM-50")]
    public void Renders_a_check_mark_by_default_and_its_child_content_instead_when_given()
    {
        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, true));
        Assert.Equal("✔️", cut.Find("span").TextContent);

        IRenderedComponent<TestItemIndicator> custom = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, true).AddChildContent("<b>on</b>"));
        Assert.Equal("on", custom.Find("span").TextContent);
    }

    [Fact(DisplayName = "port: an indicator selected at mount carries no starting phase, and one selection creates hands data-starting-style to the module")]
    [Trait("Requirement", "RND-ANI-01")]
    public void An_indicator_selected_at_mount_carries_no_starting_phase()
    {
        IRenderedComponent<TestItemIndicator> mountedSelected = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, true));
        Assert.False(mountedSelected.Find("span").HasAttribute("data-starting-style"));

        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, false));
        cut.Render(p => p.Add(x => x.Selected, true));
        Assert.True(cut.Find("span").HasAttribute("data-starting-style"));
    }

    // The module reads the selection from the applied batch (OpenSelector), so only a KeepMounted change is sent again.
    [Fact(DisplayName = "port: an indicator re-rendered with unchanged parameters, or with a new selection, sends no update; a KeepMounted change sends one")]
    [Trait("Requirement", "RND-ANI-02")]
    public void An_indicator_sends_an_update_only_for_a_KeepMounted_change()
    {
        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, true));
        Assert.Single(transitions.Invocations["attach"]);

        cut.Render(p => p.Add(x => x.Selected, true));
        cut.Render(p => p.Add(x => x.Selected, false));
        Assert.Empty(handle.Invocations["update"]);

        cut.Render(p => p.Add(x => x.KeepMounted, true));
        Assert.Single(handle.Invocations["update"]);
    }

    // The pre-release audit's popup F3, every consumer of the transitions module's completion (ADR 04 Amendments
    // 2026-12-03): on Server the first exit's end can reach C# after C# applied a second open change and a third, whose
    // batches the page had not applied when it reported. The revisions are the part's count of open changes: the module
    // stamps the last count it received plus the changes it applied since.
    [Fact(DisplayName = "port: an exit completion that a reselection and a second deselection overtook keeps the indicator until the second exit ends")]
    [Trait("Requirement", "RND-ANI-02")]
    [Trait("Requirement", "TRN-ANI-18")]
    public async Task An_exit_completion_that_a_reselection_and_a_second_deselection_overtook_keeps_the_indicator()
    {
        IRenderedComponent<TestItemIndicator> cut = context.Render<TestItemIndicator>(p => p.Add(x => x.Selected, true));
        cut.Render(p => p.Add(x => x.Selected, false));
        cut.Render(p => p.Add(x => x.Selected, true));
        cut.Render(p => p.Add(x => x.Selected, false));
        TransitionsTwin twin = ((DotNetObjectReference<TransitionsTwin>)transitions.Invocations["attach"][^1].Arguments[2]!).Value;

        // The first deselection's end: attached at count 1, the open state it was first shown in, one change applied since.
        await cut.InvokeAsync(() => twin.OnTransitionComplete("""{"open":false,"revision":2}"""));
        Assert.Single(cut.FindAll("span"));

        await cut.InvokeAsync(() => twin.OnTransitionComplete("""{"open":false,"revision":4}"""));
        Assert.Empty(cut.FindAll("span"));
    }

    private Task CompleteExitAsync(IRenderedComponent<TestItemIndicator> cut)
    {
        TransitionsTwin twin = ((DotNetObjectReference<TransitionsTwin>)transitions.Invocations["attach"][^1].Arguments[2]!).Value;
        return cut.InvokeAsync(() => twin.ReportCompletion(open: false));
    }
}
