using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, ADR 04 Amendments 2026-12-03: the moves the list's keys made while its registry was stale come as one report, their
/// array in order, and the menu calls <c>OnItemHighlighted</c> for each, as Base UI's <c>syncHighlightedItem</c> runs for
/// every committed <c>activeIndex</c> (MenuRoot.tsx:580-622).
/// </summary>
public sealed class MenuHighlightReportTests : BunitContext
{
    private const string Prefix = "./_content/Iodine.Headless.Blazor/js/";

    private const string KeyJson = """{"kind":"KeyboardEvent","type":"keydown","key":"ArrowDown","code":"ArrowDown","altKey":false,"ctrlKey":false,"metaKey":false,"shiftKey":false,"pointerType":null,"detail":0,"buttons":0,"target":null,"defaultPrevented":false,"timeStamp":1}""";

    private static readonly string[] s_items = ["Rename", "Copy", "Delete"];

    private readonly BunitJSModuleInterop composite;

    public MenuHighlightReportTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddIodineHeadlessBlazor();
        composite = JSInterop.SetupModule(Prefix + "composite.js");
        composite.SetupModule("attach", _ => true);
        BunitJSModuleInterop popup = JSInterop.SetupModule(Prefix + "popup.js");
        popup.SetupModule("attach", _ => true);
    }

    [Fact(DisplayName = "port: a highlight report of several moves calls OnItemHighlighted for each in order, with its item, label and key")]
    [Trait("Requirement", "MNU-EVT-10")]
    [Trait("Requirement", "CMP-EVT-04")]
    public async Task A_highlight_report_of_several_moves_calls_OnItemHighlighted_for_each_in_order()
    {
        List<MenuItemHighlightedEventArgs> highlights = [];
        IRenderedComponent<RecordingErrorBoundary> cut = Render<RecordingErrorBoundary>(p => p.AddChildContent(Menu(args => highlights.Add(args))));
        string[] ids = [.. cut.FindAll("[role=menuitem]").Select(item => item.Id!)];
        CompositeTwin twin = await cut.InvokeAsync(() => ((DotNetObjectReference<CompositeTwin>)composite.Invocations["attach"].Last(attach => attach.Arguments[1] is string json && json.Contains("\"floating\":{", StringComparison.Ordinal)).Arguments[2]!).Value);
        string json = "[" + string.Join(",", ids.Select((id, index) => $$"""{"index":{{index}},"itemId":"{{id}}","event":{{KeyJson}},"revision":0,"act":{{index + 1}},"label":"{{s_items[index]}}"}""")) + "]";

        await cut.InvokeAsync(() => twin.OnListHighlight(json));

        Assert.Equal(ids, highlights.Select(args => args.ItemId));
        Assert.Equal(s_items, highlights.Select(args => args.Details.Label));
        Assert.All(highlights, args => Assert.Equal(EventReason.Keyboard, args.Details.Reason));
        Assert.Empty(cut.Instance.Errors);
    }

    private RenderFragment Menu(Action<MenuItemHighlightedEventArgs> onItemHighlighted) => builder =>
    {
        builder.OpenComponent<MenuRoot<NoPayload>>(0);
        builder.AddComponentParameter(1, nameof(MenuRoot<NoPayload>.DefaultOpen), true);
        builder.AddComponentParameter(2, nameof(MenuRoot<NoPayload>.OnItemHighlighted), EventCallback.Factory.Create(this, onItemHighlighted));
        builder.AddComponentParameter(3, nameof(MenuRoot<NoPayload>.ChildContent), (RenderFragment)(root =>
        {
            root.OpenComponent<MenuTrigger<NoPayload>>(0);
            root.AddComponentParameter(1, nameof(MenuTrigger<NoPayload>.ChildContent), (RenderFragment)(text => text.AddContent(0, "Open")));
            root.CloseComponent();
            root.OpenComponent<MenuPortal>(2);
            root.AddComponentParameter(3, nameof(MenuPortal.ChildContent), (RenderFragment)(portal =>
            {
                portal.OpenComponent<MenuPositioner>(0);
                portal.AddComponentParameter(1, nameof(MenuPositioner.ChildContent), (RenderFragment)(positioner =>
                {
                    positioner.OpenComponent<MenuPopup>(0);
                    positioner.AddComponentParameter(1, nameof(MenuPopup.ChildContent), (RenderFragment)(content =>
                    {
                        foreach (string label in s_items)
                        {
                            content.OpenComponent<MenuItem>(0);
                            content.SetKey(label);
                            content.AddComponentParameter(1, nameof(MenuItem.ChildContent), (RenderFragment)(text => text.AddContent(0, label)));
                            content.CloseComponent();
                        }
                    }));
                    positioner.CloseComponent();
                }));
                portal.CloseComponent();
            }));
            root.CloseComponent();
        }));
        builder.CloseComponent();
    };
}
