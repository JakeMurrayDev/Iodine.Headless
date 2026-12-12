namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The collection of the classes that set the static-content skip switch (ADR 16 Amendments 2026-12-12), run with
/// parallelization disabled: after the parallel collections, one class at a time, since the switch is process-wide, the
/// library reads it once, and every other test runs with the skip on.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StaticContentSkipCollection
{
    /// <summary>The collection's name, which each class names in its <c>[Collection]</c> attribute.</summary>
    public const string Name = "StaticContentSkip";
}
