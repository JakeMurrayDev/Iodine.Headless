using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Rendering;

/// <summary>Inspects <see cref="RenderFragment"/> delegates to identify stateless fragments that capture no instance state.</summary>
internal static class PartRenderFragments
{
    /// <summary>Determines whether <paramref name="fragment"/> is null, a static method, or a compiler-cached non-capturing lambda.</summary>
    /// <param name="fragment">The fragment to inspect.</param>
    /// <returns><see langword="true"/> when the fragment captures no mutable instance state; otherwise, <see langword="false"/>.</returns>
    public static bool IsStateless(RenderFragment? fragment)
    {
        if (fragment is null)
        {
            return true;
        }

        object? target = fragment.Target;
        return target is null || string.Equals(target.GetType().Name, "<>c", StringComparison.Ordinal);
    }
}
