using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components.Menu;

// UTL-ARIA-01: internals/resolvePopupLabel.test.tsx's three titles against the port's resolver (Menu/PopupLabel.Resolve,
// resolvePopupLabel's port in Menu's folder, its only user). Base UI's "server-created" render element reaches the client
// as a `react.lazy` wrapper the resolver unwraps; the port's counterpart is a static element Razor folds into a markup
// frame, whose start tag the resolver parses (Rendering/RenderedId.SubstituteRootAttribute).
/// <summary>The <c>aria-labelledby</c> a menu popup or list falls back to (UTL-ARIA-01), with the titles of <c>resolvePopupLabel.test.tsx</c>.</summary>
public sealed class PopupLabelTests
{
    [Fact(DisplayName = "falls back to the trigger id")]
    [Trait("Requirement", "UTL-ARIA-01")]
    [Trait("Coverage", "citations-internal")]
    public void Falls_back_to_the_trigger_id() => Assert.Equal("trigger", PopupLabel.Resolve(new Dictionary<string, object>(), "trigger"));

    [Fact(DisplayName = "uses a render element's own label instead of the trigger")]
    [Trait("Requirement", "UTL-ARIA-01")]
    [Trait("Coverage", "citations-internal")]
    public void Uses_a_render_elements_own_label_instead_of_the_trigger()
    {
        RenderFragment render = builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "aria-label", "Commands");
            builder.CloseElement();
        };

        Assert.Null(PopupLabel.Resolve(new Dictionary<string, object>(), "trigger", render));
    }

    [Fact(DisplayName = "reads a server-created render element's label")]
    [Trait("Requirement", "UTL-ARIA-01")]
    [Trait("Coverage", "citations-internal")]
    public void Reads_a_server_created_render_elements_label()
    {
        RenderFragment render = builder => builder.AddMarkupContent(0, "<div aria-label=\"Commands\"></div>");

        Assert.Null(PopupLabel.Resolve(new Dictionary<string, object>(), "trigger", render));
    }
}
