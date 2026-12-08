using Xunit.Sdk;

namespace Iodine.Headless.Blazor.Tests.Components;

// ADR 16 Amendments 2026-11-19 (issue 304): a budget passes when its figure is at most its pin plus the tolerance; the
// failure message prints the figure, the pin and the tolerance. ADR 16 Amendments 2026-12-01 (audit F6): the tolerance
// is 10 % of the pin, at least 16 B and at most 256 B (it was 256 B for every pin).
// The fix is the test host's AllocationSampler, not src/, so these pass against the base's src/ and carry the coverage
// marker (ADR 11 Amendments 2026-11-19, fixture-side fixes); their reds are against the old sampler.
/// <summary>The shared budget assertion and its tolerance.</summary>
public sealed class AllocationBudgetToleranceTests
{
    [Fact(DisplayName = "a figure up to the pin plus its tolerance passes the budget")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Coverage", "issue-304")]
    public void A_figure_up_to_the_pin_plus_the_tolerance_passes()
    {
        Assert.Equal(256, AllocationSampler.ToleranceFor(6400));

        AllocationSampler.AssertWithinBudget(6400, 6400, "a re-render");
        AllocationSampler.AssertWithinBudget(6401, 6400, "a re-render");
        AllocationSampler.AssertWithinBudget(6656, 6400, "a re-render");
    }

    [Fact(DisplayName = "a figure over the pin plus the tolerance fails with the figure, the pin and the tolerance")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Coverage", "issue-304")]
    public void A_figure_over_the_pin_plus_the_tolerance_fails()
    {
        TrueException error = Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(6657, 6400, "a re-render"));

        Assert.StartsWith("a re-render allocated 6657 bytes; the pin is 6400 bytes and the tolerance 256 bytes (at most 6656)", error.Message, StringComparison.Ordinal);
    }

    // Zero pins, chosen by the user 2026-11-19 (issue 304): a title pinned at 0 asserts that a path allocates nothing.
    [Fact(DisplayName = "a pin of 0 B stays exact: 0 bytes pass and 1 byte fails")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Coverage", "issue-304")]
    public void A_zero_pin_stays_exact()
    {
        AllocationSampler.AssertWithinBudget(0, 0, "a notification");

        TrueException error = Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(1, 0, "a notification"));

        Assert.StartsWith("a notification allocated 1 bytes; the pin is 0 bytes and the tolerance 0 bytes (at most 0)", error.Message, StringComparison.Ordinal);
    }

    // Audit 2026-12-01 (F6; ADR 16 Amendments 2026-12-01): the tolerance is 10 % of the pin, at least 16 B and at most
    // 256 B. The 256 B absolute tolerance let a 40 B pin pass at 296 B, a 7x regression of a small hot path.
    [Fact(DisplayName = "a 40 B pin fails at 64 B: a small pin's tolerance is 16 B")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Coverage", "audit-2026-12-01-F6")]
    public void A_small_pin_has_a_sixteen_byte_tolerance()
    {
        AllocationSampler.AssertWithinBudget(56, 40, "a hover");

        TrueException error = Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(64, 40, "a hover"));

        Assert.StartsWith("a hover allocated 64 bytes; the pin is 40 bytes and the tolerance 16 bytes (at most 56)", error.Message, StringComparison.Ordinal);
        Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(57, 40, "a hover"));
    }

    [Fact(DisplayName = "a pin between 160 B and 2,560 B has a tolerance of 10 % of the pin")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Coverage", "audit-2026-12-01-F6")]
    public void A_middle_pin_has_a_ten_percent_tolerance()
    {
        Assert.Equal(16, AllocationSampler.ToleranceFor(160));
        Assert.Equal(100, AllocationSampler.ToleranceFor(1000));
        Assert.Equal(255, AllocationSampler.ToleranceFor(2552));

        AllocationSampler.AssertWithinBudget(1100, 1000, "a keystroke");
        Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(1101, 1000, "a keystroke"));

        AllocationSampler.AssertWithinBudget(2807, 2552, "a hold tick");
        TrueException error = Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(2808, 2552, "a hold tick"));
        Assert.StartsWith("a hold tick allocated 2808 bytes; the pin is 2552 bytes and the tolerance 255 bytes (at most 2807)", error.Message, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "a pin of 2,560 B or more keeps the 256 B tolerance")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Coverage", "audit-2026-12-01-F6")]
    public void A_large_pin_keeps_the_256_byte_tolerance()
    {
        AllocationSampler.AssertWithinBudget(2816, 2560, "a re-render");
        Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(2817, 2560, "a re-render"));

        AllocationSampler.AssertWithinBudget(4466672, 4466416, "a value change");
        Assert.Throws<TrueException>(() => AllocationSampler.AssertWithinBudget(4466673, 4466416, "a value change"));
    }
}
