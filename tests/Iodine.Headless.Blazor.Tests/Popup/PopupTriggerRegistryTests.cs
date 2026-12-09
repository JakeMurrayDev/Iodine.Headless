// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The trigger registry at L1 (utils/popups/popupTriggerMap.test.ts and the PopupTriggerMap block of
/// utils/popups/popupStoreUtils.test.tsx, titles verbatim; PSH-STA-33, PSH-EDGE-07). An element
/// is the registering part plus its element (settled by the orchestrator 2026-10-27), so a fresh owner object stands for a
/// fresh DOM element. The duplicate-id check throws in every build (design point 6 of M4 track 1, settled by the
/// orchestrator 2026-10-27; ADR 02 Amendments 2026-10-27), so the production title is restated.
/// </summary>
public sealed class PopupTriggerRegistryTests
{
    private const string MultipleIds = "Iodine: A trigger element cannot be registered under multiple IDs in `PopupTriggerMap`.";

    private static PopupTriggerElement CreateButton() => new(new object());

    [Fact(DisplayName = "adds and retrieves elements by id")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Adds_and_retrieves_elements_by_id()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("trigger", button);

        Assert.Equal(button, map.GetById("trigger"));
        Assert.True(map.HasElement(button));
        Assert.True(map.HasMatchingElement(element => element == button));
        Assert.Equal(1, map.Count);
    }

    [Fact(DisplayName = "replaces an existing element when the id is reused")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Replaces_an_existing_element_when_the_id_is_reused()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement first = CreateButton();
        PopupTriggerElement second = CreateButton();

        map.Add("trigger", first);
        map.Add("trigger", second);

        Assert.Equal(second, map.GetById("trigger"));
        Assert.False(map.HasElement(first));
        Assert.True(map.HasElement(second));
        Assert.Equal(1, map.Count);
    }

    [Fact(DisplayName = "deletes elements by id")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Deletes_elements_by_id()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("trigger", button);
        Assert.Equal(1, map.Count);
        map.Delete("trigger");

        Assert.Null(map.GetById("trigger"));
        Assert.False(map.HasElement(button));
        Assert.False(map.HasMatchingElement(element => element == button));
        Assert.Equal(0, map.Count);
    }

    [Fact(DisplayName = "does not duplicate when the same element is added twice with the same id")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Does_not_duplicate_when_the_same_element_is_added_twice_with_the_same_id()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("trigger", button);
        map.Add("trigger", button);

        Assert.Equal(button, map.GetById("trigger"));
        Assert.Equal(1, map.Count);
    }

    [Fact(DisplayName = "throws in non-production when the same element is registered under multiple ids")]
    [Trait("Requirement", "PSH-EDGE-07")]
    public void Throws_in_non_production_when_the_same_element_is_registered_under_multiple_ids()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("first", button);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => map.Add("second", button));
        Assert.Equal(MultipleIds, exception.Message);
    }

    [Fact(DisplayName = "allows re-registering an element under a new id after it was deleted")]
    [Trait("Requirement", "PSH-EDGE-07")]
    public void Allows_re_registering_an_element_under_a_new_id_after_it_was_deleted()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("first", button);
        map.Delete("first");
        map.Add("second", button);

        Assert.Equal(button, map.GetById("second"));
        Assert.Equal(1, map.Count);
    }

    [Fact(DisplayName = "keeps an unrelated element claim when another id is deleted")]
    [Trait("Requirement", "PSH-EDGE-07")]
    public void Keeps_an_unrelated_element_claim_when_another_id_is_deleted()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement first = CreateButton();
        PopupTriggerElement second = CreateButton();

        map.Add("first", first);
        map.Add("second", second);
        map.Delete("second");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => map.Add("other", first));
        Assert.Equal(MultipleIds, exception.Message);
    }

    [Fact(DisplayName = "allows an element evicted by id reuse to register under a new id")]
    [Trait("Requirement", "PSH-EDGE-07")]
    public void Allows_an_element_evicted_by_id_reuse_to_register_under_a_new_id()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement first = CreateButton();
        PopupTriggerElement second = CreateButton();

        map.Add("trigger", first);
        // `first` is no longer registered under `trigger`, so it may claim another id.
        map.Add("trigger", second);
        map.Add("other", first);

        Assert.Equal(first, map.GetById("other"));
        Assert.Equal(second, map.GetById("trigger"));
        Assert.Equal(2, map.Count);
    }

    [Fact(DisplayName = "still throws when a re-added element is registered under a second id")]
    [Trait("Requirement", "PSH-EDGE-07")]
    public void Still_throws_when_a_re_added_element_is_registered_under_a_second_id()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("first", button);
        map.Add("first", button);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => map.Add("second", button));
        Assert.Equal(MultipleIds, exception.Message);
    }

    // Base UI's "does not throw in production when the same element is registered under multiple ids" (jsdom only):
    // restated, because the port throws in every build (design point 6, settled by the orchestrator 2026-10-27). The
    // registration that throws leaves the registry as it was.
    [Fact(DisplayName = "port: throws in every build when the same element is registered under multiple ids, and leaves the first registration")]
    [Trait("Requirement", "PSH-EDGE-07")]
    public void Throws_in_every_build_when_the_same_element_is_registered_under_multiple_ids_and_leaves_the_first_registration()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("first", button);
        Assert.Throws<InvalidOperationException>(() => map.Add("second", button));

        Assert.Equal(button, map.GetById("first"));
        Assert.Null(map.GetById("second"));
        Assert.True(map.HasElement(button));
        Assert.Equal(1, map.Count);
    }

    [Fact(DisplayName = "port: two registrations are the same element only when the same part registers the same element reference")]
    [Trait("Requirement", "PSH-STA-27")]
    public void Two_registrations_are_the_same_element_only_when_the_same_part_registers_the_same_element_reference()
    {
        object part = new();
        Microsoft.AspNetCore.Components.ElementReference rendered = new("element-1");

        Assert.Equal(new PopupTriggerElement(part, rendered), new PopupTriggerElement(part, new Microsoft.AspNetCore.Components.ElementReference("element-1")));
        Assert.NotEqual(new PopupTriggerElement(part, rendered), new PopupTriggerElement(part));
        Assert.NotEqual(new PopupTriggerElement(part, rendered), new PopupTriggerElement(new object(), rendered));
        Assert.Equal(new PopupTriggerElement(part), new PopupTriggerElement(part));
    }

    [Fact(DisplayName = "stores and retrieves elements by id")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Stores_and_retrieves_elements_by_id()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("trigger", button);

        Assert.Equal(button, map.GetById("trigger"));
        Assert.True(map.HasElement(button));
        Assert.True(map.HasMatchingElement(element => element == button));
    }

    [Fact(DisplayName = "replaces a registered element when the id is reused")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Replaces_a_registered_element_when_the_id_is_reused()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement first = CreateButton();
        PopupTriggerElement second = CreateButton();

        map.Add("trigger", first);
        map.Add("trigger", second);

        Assert.Equal(second, map.GetById("trigger"));
        Assert.False(map.HasElement(first));
        Assert.True(map.HasElement(second));
    }

    [Fact(DisplayName = "deletes an element and no longer matches it")]
    [Trait("Requirement", "PSH-STA-33")]
    public void Deletes_an_element_and_no_longer_matches_it()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement button = CreateButton();

        map.Add("trigger", button);
        map.Delete("trigger");

        Assert.Null(map.GetById("trigger"));
        Assert.False(map.HasElement(button));
        Assert.False(map.HasMatchingElement(element => element == button));
    }

    // ADR 16 (audit 2026-12-01, popup-floating F4): Base UI's trigger map is a Map, so registering and removing a trigger is
    // constant time and many detached triggers sharing one handle mount in linear time (popupTriggerMap.ts:1-8, 23-27). The
    // registry looked an id up by a scan, so n triggers took O(n²). The title counts the id comparisons (equality and hash
    // calls) of registering 2,000 triggers, looking each up and removing them in order: a scan makes about two million, the
    // index under 20 per trigger. A count, not a time (the review of 2026-12-01): a timing ratio can flake on a busy runner.
    [Fact]
    [Trait("Requirement", "PSH-STA-33")]
    public void Port_registering_looking_up_and_removing_many_triggers_takes_linear_time()
    {
        const int count = 2_000;
        CountingComparer comparer = new();
        PopupTriggerRegistry map = new(comparer);
        string[] ids = [.. Enumerable.Range(0, count).Select(index => "trigger-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture))];

        foreach (string id in ids)
        {
            map.Add(id, CreateButton());
        }

        foreach (string id in ids)
        {
            Assert.True(map.TryGetById(id, out _));
            map.Delete(id);
        }

        Assert.Equal(0, map.Count);
        Assert.True(comparer.Calls < 20 * count, $"{comparer.Calls} id comparisons for {count} triggers");
    }

    // The review of 2026-12-01: the indexed registry (past eight triggers) keeps Base UI's Map semantics: lookups after a
    // removal from the middle, registration order through removals, compactions and re-registrations, and a replacement in
    // place. Coverage: the scanning registry has the same semantics.
    [Fact]
    [Trait("Requirement", "PSH-STA-33")]
    [Trait("Coverage", "audit-2026-12-01-F4")]
    public void Port_a_registry_of_more_than_eight_triggers_keeps_map_order_and_lookups_through_removals()
    {
        PopupTriggerRegistry map = new();
        PopupTriggerElement[] elements = [.. Enumerable.Range(0, 12).Select(_ => CreateButton())];
        for (int i = 0; i < elements.Length; i++)
        {
            map.Add("t" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), elements[i]);
        }

        // A removal from the middle.
        map.Delete("t5");
        Assert.Equal(11, map.Count);
        Assert.Null(map.GetById("t5"));
        Assert.False(map.HasElement(elements[5]));
        Assert.Equal(elements[6], map.GetById("t6"));
        Assert.Equal(elements[11], map.GetById("t11"));
        Assert.Equal("t0", map.First.Key);

        // Removals from the front, past the point where the holes outnumber the triggers (a compaction).
        foreach (string id in new[] { "t0", "t1", "t2", "t3", "t4", "t6" })
        {
            map.Delete(id);
        }

        Assert.Equal(5, map.Count);
        Assert.Equal("t7", map.First.Key);
        for (int i = 7; i < 12; i++)
        {
            Assert.Equal(elements[i], map.GetById("t" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        // A re-registration after a removal goes last; a replacement keeps its place.
        PopupTriggerElement replacement = CreateButton();
        map.Add("t3", elements[3]);
        map.Add("t7", replacement);
        Assert.Equal(6, map.Count);
        Assert.Equal(replacement, map.GetById("t7"));
        Assert.False(map.HasElement(elements[7]));
        Assert.Equal("t7", map.First.Key);
        foreach (string id in new[] { "t7", "t8", "t9", "t10", "t11" })
        {
            map.Delete(id);
        }

        Assert.Equal("t3", map.First.Key);
        Assert.Equal(1, map.Count);
        Assert.True(map.HasMatchingElement(element => element == elements[3]));
        Assert.False(map.HasMatchingElement(element => element == elements[11]));
        Assert.Throws<InvalidOperationException>(() => map.Add("other", elements[3]));
    }

    private sealed class CountingComparer : IEqualityComparer<string>
    {
        public int Calls { get; private set; }

        public bool Equals(string? x, string? y)
        {
            Calls++;
            return string.Equals(x, y, StringComparison.Ordinal);
        }

        public int GetHashCode(string obj)
        {
            Calls++;
            return StringComparer.Ordinal.GetHashCode(obj);
        }
    }
}
