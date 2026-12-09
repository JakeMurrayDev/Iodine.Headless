using Iodine.Headless.Blazor.Interop;
using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor;

// Issue 90 (design point 10-90a (a), refined as (a2), chosen by the user 2026-11-30): a port part with no Base UI
// counterpart. One PartIdGenerator serves one runtime, so a page with a Server island and a WebAssembly island drew the
// same `base-ui-<n>` ids, and the same tokens that key the modules' page-wide maps, in both. The scope sets its runtime's
// prefix on the interactive pass, before its children draw; the prerender stays unprefixed (the island's live ids already
// restart at activation). A part the runtime drew before the scope rendered keeps the unprefixed form, so every island of
// that runtime is wrapped. It renders no element (ADR 16 rule 9's fixed content, no cascade).
/// <summary>
/// Gives the ids and tokens the parts of this runtime generate a prefix of their own, so a page that hosts a Server
/// island and a WebAssembly island does not draw the same ids in both. Under <c>&lt;PartIdScope Prefix="w"&gt;</c> the
/// generated ids read <c>base-ui-w-&lt;n&gt;</c> instead of <c>base-ui-&lt;n&gt;</c>.
/// </summary>
/// <remarks>
/// The prefix applies to the whole runtime (a Server circuit, or the WebAssembly application), not only to the scope's
/// children: wrap every island of one runtime, for example every WebAssembly island, in a scope with the same prefix. A
/// second scope with a different prefix in the same runtime is ignored with a development warning, and the first prefix
/// stays. A part that runtime rendered before its first scope keeps the <c>base-ui-&lt;n&gt;</c> form. The prerender
/// draws unprefixed ids; the interactive pass draws the prefixed ones. The scope renders no element.
/// </remarks>
public sealed class PartIdScope : ComponentBase
{
    private string? applied;

    [Inject]
    private PartIdGenerator IdGenerator { get; set; } = null!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [Inject]
    private ILogger<PartIdScope> Logger { get; set; } = null!;

    /// <summary>Gets or sets the prefix of the runtime's generated ids.</summary>
    /// <value>
    /// One or more letters, digits, hyphens or underscores, for example <c>w</c>, which makes the ids
    /// <c>base-ui-w-&lt;n&gt;</c>. Required.
    /// </value>
    [Parameter]
    [EditorRequired]
    public required string Prefix { get; set; }

    /// <summary>Gets or sets the content whose parts draw the prefixed ids.</summary>
    /// <value>The child content, or <see langword="null"/>.</value>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><see cref="Prefix"/> is empty or holds a character other than a letter, a digit, a hyphen or an underscore.</exception>
    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(Prefix) || !Prefix.All(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException($"`<PartIdScope Prefix=\"{Prefix}\">` takes one or more letters, digits, hyphens or underscores.", nameof(Prefix));
        }

        // The prerender stays unprefixed; the interactive pass sets the runtime's prefix before the children draw.
        if (!RendererInfo.IsInteractive || string.Equals(applied, Prefix, StringComparison.Ordinal))
        {
            return;
        }

        applied = Prefix;
        if (IdGenerator.TrySetScope(Prefix))
        {
            RuntimePageMarker.SetScope(JSRuntime, Prefix);
        }
        else if (DevelopmentWarnings.IsEnabled)
        {
            DevelopmentWarnings.Write(Logger, $"Iodine: `<PartIdScope Prefix=\"{Prefix}\">` is ignored: this runtime's parts already draw their ids with the prefix `{IdGenerator.Scope}` (`base-ui-{IdGenerator.Scope}-<n>`). One runtime takes one prefix: give every PartIdScope of its islands the same one.");
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, ChildContent);
    }
}
