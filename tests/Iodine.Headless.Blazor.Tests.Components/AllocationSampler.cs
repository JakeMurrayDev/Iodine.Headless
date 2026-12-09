namespace Iodine.Headless.Blazor.Tests.Components;

// ADR 16 rule 7; PR 127's rule, settled by the orchestrator 2026-10-28 (M4 track 8's shared-gaps PR): every allocation
// budget is measured as the least of five runs of its operation, after the warm-up, in the non-parallel AllocationBudgets
// collection. One run may land on a growth of bUnit's or the runtime's own lists, the process-state floor the Positioner
// and Tabs budgets record, so no budget samples once.
/// <summary>Measures the bytes an operation allocates on the test thread, as the least of five runs.</summary>
internal static class AllocationSampler
{
    /// <summary>The number of runs a budget takes the least of.</summary>
    public const int Runs = 5;

    // ADR 16 Amendments 2026-12-01 (audit F6): the tolerance is relative, 10 % of the pin, at least 16 B and at most 256 B
    // (ADR 16 Amendments 2026-11-19, issue 304, chose 256 B for every pin). The largest overage the Linux runners showed was
    // 2.25 % over a pin (+144 B on the Positioner's 6,400 B; 4.5 % over its floor), so 10 % leaves a margin of two; 16 B is
    // less than the smallest object (24 B), so one more allocation on a small path fails; the 256 B ceiling, above the
    // largest overage seen (+208 B), keeps every pin of 2,560 B or more where it was. The pin stays the measured figure and
    // only tightens.
    /// <summary>The share of a pin, in percent, that a budget's figure may exceed it by.</summary>
    public const long TolerancePercent = 10;

    /// <summary>The fewest bytes a non-zero pin's figure may exceed it by.</summary>
    public const long MinimumToleranceBytes = 16;

    /// <summary>The most bytes a pin's figure may exceed it by.</summary>
    public const long MaximumToleranceBytes = 256;

    /// <summary>Runs <paramref name="operation"/> five times and returns the fewest bytes one run allocated.</summary>
    /// <param name="operation">The operation, which must leave the state as it found it.</param>
    /// <returns>The least of the five measurements.</returns>
    public static long LeastOfFive(Action operation) => LeastOfFive(_ => operation());

    /// <summary>Runs <paramref name="operation"/> once per run index and returns the fewest bytes one run allocated.</summary>
    /// <param name="operation">The operation, given the run's index (0 to 4), for operations that need a fresh input each run.</param>
    /// <returns>The least of the five measurements.</returns>
    public static long LeastOfFive(Action<int> operation)
    {
        long least = long.MaxValue;
        for (int run = 0; run < Runs; run++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            operation(run);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return least;
    }

    /// <summary>The bytes a budget's figure may exceed its pin by: 10 % of the pin, at least 16 B and at most 256 B, or 0 for a pin of 0.</summary>
    /// <param name="pin">The budget's pin.</param>
    /// <returns>The tolerance in bytes.</returns>
    public static long ToleranceFor(long pin) => pin == 0 ? 0 : Math.Clamp(pin * TolerancePercent / 100, MinimumToleranceBytes, MaximumToleranceBytes);

    /// <summary>Asserts that a measured figure is within its budget: at most the pin plus <see cref="ToleranceFor(long)"/>, or exactly 0 for a pin of 0.</summary>
    /// <param name="figure">The measured bytes, the least of five runs.</param>
    /// <param name="pin">The budget's pin, the figure measured when it was set.</param>
    /// <param name="what">What was measured, the start of the failure message, for example "a hold tick".</param>
    public static void AssertWithinBudget(long figure, long pin, string what)
    {
        // Zero pins, chosen by the user 2026-11-19 (issue 304): a title pinned at 0 asserts that a path allocates nothing.
        long tolerance = ToleranceFor(pin);
        long limit = pin + tolerance;
        Assert.True(figure <= limit, $"{what} allocated {figure} bytes; the pin is {pin} bytes and the tolerance {tolerance} bytes (at most {limit})");
    }
}
