using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

// Family tests use the project's root namespace (tests/Iodine.Headless.Blazor.Tests.Components/CONTEXT.md).
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2: <c>MenuFilterRoot.react17.test.tsx</c> "omits partial ids during SSR and wires relationships after hydration"
/// (MNU-DOM-21, MNU-ARIA-03; 2026-12-02, untested citations). Base UI renders without <c>React.useId</c>, whose fallback
/// ids exist only after hydration (MNU-EDGE-08, withdrawn); the port's ids exist at the first render. What the title
/// asserts holds for both: the server's HTML (HtmlRenderer, as a prerender) carries no partial id, and the interactive
/// render wires the trigger to the popup and the input to the list, with ids from the generator.
/// </summary>
public sealed class MenuFilterHydrationTests : BunitContext
{
    public MenuFilterHydrationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddIodineHeadlessBlazor();
    }

    [Fact(DisplayName = "omits partial ids during SSR and wires relationships after hydration")]
    [Trait("Requirement", "MNU-DOM-21")]
    [Trait("Requirement", "MNU-ARIA-03")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task Omits_partial_ids_during_SSR_and_wires_relationships_after_hydration()
    {
        await using (HtmlRenderer renderer = new(Services, NullLoggerFactory.Instance))
        {
            string html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<MenuFilterHydrationHost>(ParameterView.Empty)).ToHtmlString());
            using AngleSharp.Html.Dom.IHtmlDocument document = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html);

            Assert.Null(document.QuerySelector("[id*=\"undefined\"]"));
            Assert.Null(document.QuerySelector("[id=\"\"]"));
        }

        IRenderedComponent<MenuFilterHydrationHost> cut = Render<MenuFilterHydrationHost>();
        IElement trigger = cut.Find("button");
        IElement popup = cut.Find("[role=dialog]");
        IElement input = cut.Find("[role=searchbox]");
        IElement list = cut.Find("[role=menu]");
        IElement item = cut.Find("[role=menuitem]");

        cut.WaitForAssertion(() => Assert.Equal(popup.GetAttribute("id"), cut.Find("button").GetAttribute("aria-controls")));
        Assert.Equal("Actions", trigger.TextContent);
        Assert.Equal(list.GetAttribute("id"), input.GetAttribute("aria-controls"));
        Assert.Matches("^base-ui-\\d+", item.GetAttribute("id"));
    }
}
