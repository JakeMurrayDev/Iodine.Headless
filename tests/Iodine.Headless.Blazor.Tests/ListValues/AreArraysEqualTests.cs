using Iodine.Headless.Blazor.Utilities;

namespace Iodine.Headless.Blazor.Tests.ListValues;

// UTL-EDGE-15 (packages/utils/src/areArraysEqual.ts): areArraysEqual.test.ts's eleven titles verbatim. The port has no
// separate helper; its element-wise list comparison is ItemEquality.IsDirty's list form, Base UI's isSelectedValueDirty
// (internals/itemEquality.ts:23-35), which returns !areArraysEqual(current, initial, compareItemEquality). A null comparer
// is Base UI's default, Object.is (Equality.Is); a supplied comparer is consulted for every pair of non-null values.
/// <summary>The element-wise list equality the value-typed list families use, with the titles of <c>areArraysEqual.test.ts</c>.</summary>
public sealed class AreArraysEqualTests
{
    [Fact(DisplayName = "returns true for arrays with the same elements in the same order")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Returns_true_for_arrays_with_the_same_elements_in_the_same_order() => Assert.True(AreArraysEqual<int>([1, 2, 3], [1, 2, 3]));

    [Fact(DisplayName = "returns false when elements differ")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Returns_false_when_elements_differ() => Assert.False(AreArraysEqual<int>([1, 2, 3], [1, 2, 4]));

    [Fact(DisplayName = "returns false when lengths differ")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Returns_false_when_lengths_differ() => Assert.False(AreArraysEqual<int>([1, 2, 3], [1, 2]));

    [Fact(DisplayName = "returns true for the same array reference")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Returns_true_for_the_same_array_reference()
    {
        int[] arr = [1, 2, 3];
        Assert.True(AreArraysEqual(arr, arr));
    }

    [Fact(DisplayName = "returns true for two empty arrays")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Returns_true_for_two_empty_arrays() => Assert.True(AreArraysEqual<int>([], []));

    [Fact(DisplayName = "treats NaN as equal to NaN (Object.is semantics)")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Treats_NaN_as_equal_to_NaN() => Assert.True(AreArraysEqual<double>([double.NaN], [double.NaN]));

    [Fact(DisplayName = "treats 0 as different from -0 (Object.is semantics)")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Treats_0_as_different_from_negative_0() => Assert.False(AreArraysEqual<double>([0.0], [-0.0]));

    [Fact(DisplayName = "compares by reference by default")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Compares_by_reference_by_default() => Assert.False(AreArraysEqual<Item>([new(1)], [new(1)]));

    [Fact(DisplayName = "uses the provided comparer")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Uses_the_provided_comparer()
    {
        Item[] a = [new(1), new(2)];
        Item[] b = [new(1), new(2)];

        Assert.True(AreArraysEqual(a, b, (x, y) => x.Id == y.Id));
    }

    [Fact(DisplayName = "lets the provided comparer override Object.is semantics")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Lets_the_provided_comparer_override_Object_is_semantics() => Assert.True(AreArraysEqual<double>([0.0], [-0.0], (a, b) => a == b));

    [Fact(DisplayName = "consults the provided comparer even for the same array reference")]
    [Trait("Requirement", "UTL-EDGE-15")]
    [Trait("Coverage", "citations-internal")]
    public void Consults_the_provided_comparer_even_for_the_same_array_reference()
    {
        int[] arr = [1, 2, 3];
        int calls = 0;

        Assert.False(AreArraysEqual(arr, arr, (_, _) =>
        {
            calls++;
            return false;
        }));
        Assert.True(calls > 0);
    }

    private static bool AreArraysEqual<T>(IReadOnlyList<T> array1, IReadOnlyList<T> array2, Func<T, T, bool>? itemComparer = null) =>
        !ItemEquality.IsDirty(array1, array2, itemComparer);

    // A class, so the default comparison is by reference, as Base UI's `{ id: 1 }` literals are.
    private sealed class Item(int id)
    {
        public int Id { get; } = id;
    }
}
