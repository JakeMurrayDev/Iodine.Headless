namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The collection of the classes that turn the development warnings switch off (as a production app has it), run with
/// parallelization disabled: after the parallel collections, one class at a time, since the switch is process-wide and every
/// other test runs with it on (TestSupport/DevelopmentWarningsSwitch). A class that turned it off in a parallel collection
/// silenced the warnings of any test that wrote one meanwhile: "AlertDialog handle is closed and names itself in warnings
/// while no root is attached" and its neighbour received no message at all when they ran inside ControlledTests' switch-off
/// window (2026-12-03). The Components project's collection of the same name is the precedent.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DevelopmentWarningsOffCollection
{
    /// <summary>The collection's name, which each class names in its <c>[Collection]</c> attribute.</summary>
    public const string Name = "DevelopmentWarningsOff";
}
