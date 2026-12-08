using System.Reflection;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace (tests/Iodine.Headless.Blazor.Tests.Components/CONTEXT.md).
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// An interactive <see cref="RendererInfo"/> for a context whose parts read it, which bUnit requires a test to set: Form
/// reads it for FRM-DOM-02's marker (the review of the field and form audit, item 4). The default is applied when the
/// renderer creates its first component, after every service is registered, so a title may still register services after
/// the context is built; a title that set its own before rendering keeps it.
/// </summary>
internal static class InteractiveRendererInfo
{
    /// <summary>Applies an interactive WebAssembly <see cref="RendererInfo"/> at the first render, unless the title set one.</summary>
    /// <param name="context">The test's context.</param>
    public static void UseInteractiveRendererInfo(this BunitContext context) => context.ComponentFactories.Add(new DefaultOnFirstComponent(context));

    // A component factory that creates nothing: bUnit asks it about every component the renderer creates, the first time
    // once the renderer exists.
    private sealed class DefaultOnFirstComponent(BunitContext context) : IComponentFactory
    {
        private static readonly PropertyInfo s_rendererInfo = typeof(BunitRenderer).GetProperty("RendererInfo", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private bool applied;

        public bool CanCreate(Type componentType)
        {
            if (!applied)
            {
                applied = true;
                if (!IsSet(context.Renderer))
                {
                    context.Renderer.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
                }
            }

            return false;
        }

        public IComponent Create(Type componentType) => throw new NotSupportedException("This factory creates no component.");

        // bUnit's renderer throws MissingRendererInfoException from the getter until a RendererInfo is set.
        private static bool IsSet(BunitRenderer renderer)
        {
            try
            {
                _ = s_rendererInfo.GetValue(renderer);
                return true;
            }
            catch (TargetInvocationException exception) when (exception.InnerException is MissingRendererInfoException)
            {
                return false;
            }
        }
    }
}
