namespace Iodine.Headless.Blazor.Tests.Slider;

// SLD-STA-09 (SliderRoot.tsx:39-47, areValuesEqual): a candidate equal to the raw value is dropped without a callback; two
// lists are equal by length and areArraysEqual's default, Object.is per element (packages/utils/src/areArraysEqual.ts:9-27),
// so NaN equals NaN and -0 differs from 0, as UTL-EDGE-15's titles assert. A single number compares by `===`.
/// <summary>The raw-value comparison that decides whether a slider candidate is reported (SLD-STA-09).</summary>
public sealed class SliderRawValueTests
{
    [Fact(DisplayName = "port: a range candidate equals the raw values by Object.is per element, so NaN equals NaN and -0 differs from 0")]
    [Trait("Requirement", "SLD-STA-09")]
    [Trait("Requirement", "UTL-EDGE-15")]
    public void A_range_candidate_equals_the_raw_values_by_Object_is_per_element()
    {
        Assert.True(SliderRoot.SameRaw(new SliderValues([double.NaN, 5]), new SliderValues([double.NaN, 5])));
        Assert.False(SliderRoot.SameRaw(new SliderValues([-0.0, 5]), new SliderValues([0.0, 5])));
        Assert.True(SliderRoot.SameRaw(new SliderValues([1.0, 5]), new SliderValues([1.0, 5])));
        Assert.False(SliderRoot.SameRaw(new SliderValues([1.0, 5]), new SliderValues([1.0, 6])));
    }

    [Fact(DisplayName = "port: a single candidate equals the raw value by ===, so -0 equals 0")]
    [Trait("Requirement", "SLD-STA-09")]
    [Trait("Coverage", "citations-internal")]
    public void A_single_candidate_equals_the_raw_value_by_strict_equality()
    {
        Assert.True(SliderRoot.SameRaw(new SliderValues(-0.0), new SliderValues(0.0)));
        Assert.False(SliderRoot.SameRaw(new SliderValues(1.0), new SliderValues([1.0])));
    }
}
