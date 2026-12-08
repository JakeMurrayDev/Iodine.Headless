using Bunit;
using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// <see cref="PartIdScope"/> at L2 (issue 90; design point 10-90a (a), refined as (a2), chosen by the user 2026-11-30): it
/// sets its runtime's scope before its children draw, only once the renderer is interactive, and a second, different
/// prefix in the same runtime keeps the first with a development warning. A test-only child draws an id when it
/// initializes, as a part does before its first render.
/// </summary>
public sealed class PartIdScopeTests : IDisposable
{
    private readonly BunitContext context = new();
    private readonly CapturingLogger<PartIdScope> logger = new();

    public PartIdScopeTests()
    {
        context.Services.AddIodineHeadlessBlazor();
        context.Services.AddSingleton<ILogger<PartIdScope>>(logger);
    }

    /// <inheritdoc />
    public void Dispose() => context.Dispose();

    [Fact(DisplayName = "port: on an interactive renderer the scope's children draw base-ui-<prefix>-<n>")]
    [Trait("Requirement", "RND-DOM-27")]
    public void On_an_interactive_renderer_the_children_draw_prefixed_ids()
    {
        context.Renderer.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        IRenderedComponent<PartIdScope> cut = context.Render<PartIdScope>(p => p
            .Add(x => x.Prefix, "w")
            .AddChildContent<DrawingChild>());

        Assert.Equal("base-ui-w-1", cut.Find("span").Id);
        Assert.Equal("w", context.Services.GetRequiredService<PartIdGenerator>().Scope);
    }

    [Fact(DisplayName = "port: the prerender leaves the ids unprefixed")]
    [Trait("Requirement", "RND-DOM-29")]
    public void The_prerender_leaves_the_ids_unprefixed()
    {
        context.Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        IRenderedComponent<PartIdScope> cut = context.Render<PartIdScope>(p => p
            .Add(x => x.Prefix, "w")
            .AddChildContent<DrawingChild>());

        Assert.Equal("base-ui-1", cut.Find("span").Id);
        Assert.Null(context.Services.GetRequiredService<PartIdGenerator>().Scope);
    }

    [Fact(DisplayName = "port: a second, different prefix in the same runtime keeps the first, with a development warning")]
    [Trait("Requirement", "RND-DOM-27")]
    public void A_second_different_prefix_keeps_the_first_with_a_development_warning()
    {
        context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        IRenderedComponent<TwoScopes> cut = context.Render<TwoScopes>();

        Assert.Equal(["base-ui-w-1", "base-ui-w-2"], cut.FindAll("span").Select(span => span.Id));
        (LogLevel level, string message) = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, level);
        Assert.Equal("Iodine: `<PartIdScope Prefix=\"cart\">` is ignored: this runtime's parts already draw their ids with the prefix `w` (`base-ui-w-<n>`). One runtime takes one prefix: give every PartIdScope of its islands the same one.", message);
    }

    [Theory(DisplayName = "port: a prefix that is empty or not letters, digits, hyphens and underscores is refused")]
    [Trait("Requirement", "RND-DOM-31")]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("w\"")]
    public void A_prefix_that_is_not_an_id_fragment_is_refused(string prefix)
    {
        context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        Assert.Throws<ArgumentException>(() => context.Render<PartIdScope>(p => p.Add(x => x.Prefix, prefix)));
    }

    /// <summary>A child that draws its id when it initializes, as a part does before its first render.</summary>
    private sealed class DrawingChild : ComponentBase
    {
        private string? id;

        [Inject]
        private PartIdGenerator Ids { get; set; } = null!;

        protected override void OnInitialized() => id = Ids.Next();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "id", id);
            builder.CloseElement();
        }
    }

    /// <summary>Two islands of one runtime whose scopes name different prefixes.</summary>
    private sealed class TwoScopes : ComponentBase
    {
        private static readonly RenderFragment s_drawing = child =>
        {
            child.OpenComponent<DrawingChild>(0);
            child.CloseComponent();
        };

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<PartIdScope>(0);
            builder.AddComponentParameter(1, nameof(PartIdScope.Prefix), "w");
            builder.AddComponentParameter(2, nameof(PartIdScope.ChildContent), s_drawing);
            builder.CloseComponent();
            builder.OpenComponent<PartIdScope>(3);
            builder.AddComponentParameter(4, nameof(PartIdScope.Prefix), "cart");
            builder.AddComponentParameter(5, nameof(PartIdScope.ChildContent), s_drawing);
            builder.CloseComponent();
        }
    }
}
