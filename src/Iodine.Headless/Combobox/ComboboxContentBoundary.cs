using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless;

// The test-forensics audit's F10 (2026-12-01; CMB-API-55, ADR 16): React re-renders nothing below a part whose own state
// changed while its `children` stayed the same elements. Blazor re-runs a part's child content whenever the part renders, so
// each render of a popup layer (Portal, Positioner, Popup) handed its children new template delegates, and a close re-rendered
// the List and every Item. A popup layer renders the consumer's content through this boundary, which renders it again only
// after the layer's parameters were set (its parent rendered it, so the content may read new state even through the same
// delegate) or when the content delegate changed; a render of the layer's own runs nothing below it.
/// <summary>Renders the consumer's content of a popup layer, again only after the layer's parameters were set.</summary>
internal sealed class ComboboxContentBoundary : IComponent
{
    private static readonly RenderFragment s_empty = static _ => { };

    private RenderHandle handle;

    private RenderFragment? content;

    private int version;

    private bool rendered;

    /// <summary>Gets or sets the content.</summary>
    [Parameter]
    public RenderFragment? Content { get; set; }

    /// <summary>Gets or sets the layer's parameter-set count, which renders the content again when it moves.</summary>
    [Parameter]
    public int Version { get; set; }

    /// <inheritdoc />
    public Task SetParametersAsync(ParameterView parameters)
    {
        parameters.TryGetValue(nameof(Content), out RenderFragment? nextContent);
        parameters.TryGetValue(nameof(Version), out int nextVersion);
        if (!rendered || nextVersion != version || !ReferenceEquals(nextContent, content))
        {
            rendered = true;
            content = nextContent;
            version = nextVersion;
            Content = nextContent;
            Version = nextVersion;
            handle.Render(nextContent ?? s_empty);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Attach(RenderHandle renderHandle) => handle = renderHandle;

    /// <summary>A layer's boundary: the wrapped content, cached per content delegate, and the layer's parameter-set count.</summary>
    internal sealed class Wrapper
    {
        private RenderFragment? wrapped;

        private RenderFragment? wrapper;

        private int version;

        /// <summary>Records a parameter set of the layer, so the boundary renders the content again.</summary>
        public void Invalidate() => version++;

        /// <summary>Returns the content inside a boundary, the same fragment while the content is the same delegate.</summary>
        /// <param name="content">The consumer's content.</param>
        /// <returns>The wrapped content, or <see langword="null"/> for none.</returns>
        public RenderFragment? Wrap(RenderFragment? content)
        {
            if (content is null)
            {
                return null;
            }

            if (wrapper is null || !ReferenceEquals(wrapped, content))
            {
                wrapped = content;
                wrapper = Build;
            }

            return wrapper;
        }

        private void Build(RenderTreeBuilder builder)
        {
            builder.OpenComponent<ComboboxContentBoundary>(0);
            builder.AddComponentParameter(1, nameof(Content), wrapped);
            builder.AddComponentParameter(2, nameof(Version), version);
            builder.CloseComponent();
        }
    }
}
