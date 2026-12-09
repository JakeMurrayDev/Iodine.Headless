using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// useButton.test.tsx's `server-side rendering` block, "should server-side render" (UBT-DOM-11; 2026-12-02, untested
// citations): Base UI's renderToString of a disabled non-native button. HtmlRenderer renders the HTML a prerender does
// and runs no OnAfterRender, so no module attaches: the role comes from the render alone.
/// <summary>Button's attributes in a server-side render.</summary>
public sealed class ButtonServerSideRenderingTests
{
    [Fact(DisplayName = "should server-side render")]
    [Trait("Requirement", "UBT-DOM-11")]
    [Trait("Coverage", "citations-2026-12-02")]
    public async Task Should_server_side_render()
    {
        // bUnit's context supplies the IJSRuntime a prerender has (its calls are never made: no OnAfterRender runs).
        using Bunit.BunitContext context = new();
        context.Services.AddIodineHeadlessBlazor();
        await using HtmlRenderer renderer = new(context.Services, NullLoggerFactory.Instance);
        RenderFragment span = builder =>
        {
            builder.OpenElement(0, "span");
            builder.CloseElement();
        };

        string html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            HtmlRootComponent root = await renderer.RenderComponentAsync<Button>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(Button.Disabled)] = true,
                [nameof(Button.NativeButton)] = false,
                [nameof(Button.Render)] = span,
            }));
            return root.ToHtmlString();
        });
        AngleSharp.Dom.IElement first = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html).Body!.FirstElementChild!;

        Assert.Equal("span", first.LocalName);
        Assert.Equal("button", first.GetAttribute("role"));
    }
}
