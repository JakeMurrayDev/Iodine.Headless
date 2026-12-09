using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components.Rendering;

// RND-DOM-32: the titles of internals/resolveRenderedId.test.tsx's `resolveRenderedId` block that PartIdTests does not run,
// against the port's resolver (Rendering/RenderedId.Resolve, the read an owner of a published id makes). Base UI's
// "server-created" render element reaches the client as a `react.lazy` wrapper the resolver unwraps; the port's counterpart
// is a static element Razor folds into a markup frame, whose start tag the resolver parses (MarkupRootParser).
/// <summary>The id an owner reads for a part's element (RND-DOM-32), with titles of <c>resolveRenderedId.test.tsx</c>.</summary>
public sealed class RenderedIdTests
{
    [Fact(DisplayName = "ignores a render element that does not set an id")]
    [Trait("Requirement", "RND-DOM-32")]
    [Trait("Coverage", "citations-internal")]
    public void Ignores_a_render_element_that_does_not_set_an_id()
    {
        RenderFragment render = builder =>
        {
            builder.OpenElement(0, "div");
            builder.CloseElement();
        };

        Assert.Equal("explicit", RenderedId.Resolve(render, new Dictionary<string, object> { ["id"] = "explicit" }, "fallback"));
    }

    [Fact(DisplayName = "reads a server-created render element's id")]
    [Trait("Requirement", "RND-DOM-32")]
    [Trait("Coverage", "citations-internal")]
    public void Reads_a_server_created_render_elements_id()
    {
        RenderFragment render = builder => builder.AddMarkupContent(0, "<div id=\"rendered\"></div>");

        Assert.Equal("rendered", RenderedId.Resolve(render, null, "fallback"));
    }
}
