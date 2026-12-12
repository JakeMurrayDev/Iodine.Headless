using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Iodine.Headless.Blazor.Rendering;

// ADR 02 decision 5; RND-DOM-27..31. Issue 90 (design point 10-90a (a), refined as (a2), chosen by the user 2026-11-30): one
// generator serves one runtime (a Server circuit, or the WebAssembly application), so a page with a Server island and a
// WebAssembly island drew the same ids and tokens in both. A PartIdScope sets its runtime's scope, after which the ids read
// `base-ui-<scope>-<n>`; the count continues, so ids drawn before stay unique too.
/// <summary>Provides the generated ids of parts, in the form <c>base-ui-&lt;n&gt;</c>, or <c>base-ui-&lt;scope&gt;-&lt;n&gt;</c> under a <see cref="PartIdScope"/>.</summary>
/// <remarks>
/// Every part that may need an id draws one at its first render, in render order, whether or not the consumer supplied
/// one.
/// <see cref="Microsoft.Extensions.DependencyInjection.IodineHeadlessBlazorServiceCollectionExtensions.AddIodineHeadlessBlazor"/>
/// registers this class as a scoped service so prerender and the interactive pass count from the same origin.
/// </remarks>
public sealed class PartIdGenerator
{
    // ADR 08 §4
    /// <summary>Represents the prefix of every generated id.</summary>
    /// <remarks>The prefix is a DOM-level literal that keeps Base UI's form.</remarks>
    public const string Prefix = "base-ui-";

    private const int CachedCount = 256;

    private static readonly string[] s_defaultIds = CreateDefaultIds();

    private string prefix = Prefix;
    private int last;

    /// <summary>Gets the scope a <see cref="PartIdScope"/> set for this generator's runtime.</summary>
    /// <value>The scope's prefix, for example <c>w</c>; <see langword="null"/> while no scope is set.</value>
    internal string? Scope { get; private set; }

    // Re-review item 3 (ADR 05 Amendments 2026-12-01): every part injects this scoped service, so it carries the logger a
    // part's unhandled consumer-callback failures go to, created once per scope by AddIodineHeadlessBlazor.
    /// <summary>Gets the logger of consumer-callback failures a part of this scope can no longer dispatch.</summary>
    internal ILogger? ConsumerFailureLogger { get; init; }

    /// <summary>Draws the next id.</summary>
    /// <returns>
    /// <see cref="Prefix"/> followed by the next number of this generator, starting at 1 (<c>base-ui-1</c>); under a
    /// <see cref="PartIdScope"/>, <see cref="Prefix"/>, the scope, a hyphen and the next number (<c>base-ui-w-2</c>).
    /// </returns>
    public string Next()
    {
        int next = ++last;
        if (Scope is null && (uint)(next - 1) < (uint)s_defaultIds.Length)
        {
            return s_defaultIds[next - 1];
        }

        return string.Create(CultureInfo.InvariantCulture, $"{prefix}{next}");
    }

    /// <summary>Sets this runtime's scope, unless a different one is already set.</summary>
    /// <param name="scope">The prefix of the <see cref="PartIdScope"/>.</param>
    /// <returns><see langword="true"/> when the scope is now <paramref name="scope"/>; <see langword="false"/> when another scope stays.</returns>
    internal bool TrySetScope(string scope)
    {
        if (Scope is null)
        {
            Scope = scope;
            prefix = Prefix + scope + "-";
            return true;
        }

        return string.Equals(Scope, scope, StringComparison.Ordinal);
    }

    private static string[] CreateDefaultIds()
    {
        string[] ids = new string[CachedCount];
        for (int i = 0; i < CachedCount; i++)
        {
            ids[i] = string.Create(CultureInfo.InvariantCulture, $"{Prefix}{i + 1}");
        }

        return ids;
    }
}
