using System.Globalization;
using System.Text.Json;
using Iodine.Headless.Blazor.Tests.TestSupport;
using Iodine.Headless.Blazor.Utilities;

namespace Iodine.Headless.Blazor.Tests.ListValues;

// UTL-I18N-08..12, UTL-ALG-05 (internals/filter.ts; chosen by the user 2026-11-03, plan decision 10 (a)): the collator filter
// over CompareInfo, with Base UI's window of query.Length UTF-16 code units. filter.test.ts's three titles, the cache titles
// restated as equal and unequal filters (a value type over the CompareInfo .NET caches), and the L1 collation table, whose
// expected column Intl.Collator produced (Data/collation-table.mjs). CI runs under the invariant culture, so each title names
// its culture.
/// <summary>The collator filter Combobox, Autocomplete and Menu's filter mode share.</summary>
public sealed class CollatorFilterTests
{
    [Fact(DisplayName = "caches different locales separately")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void Caches_different_locales_separately()
    {
        CollatorFilter filter1 = CollatorFilter.Create(new CultureInfo("fr-FR"));
        CollatorFilter filter2 = CollatorFilter.Create(new CultureInfo("en-US"));

        Assert.NotEqual(filter1, filter2);
    }

    [Fact(DisplayName = "caches equivalent locale inputs")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void Caches_equivalent_locale_inputs()
    {
        CollatorFilter filter1 = CollatorFilter.Create(new CultureInfo("fr-FR"));
        CollatorFilter filter2 = CollatorFilter.Create(CultureInfo.GetCultureInfo("fr-FR"));

        Assert.Equal(filter1, filter2);
    }

    [Fact(DisplayName = "matches locale-aware substrings without accent sensitivity")]
    [Trait("Requirement", "UTL-I18N-09")]
    public void Matches_locale_aware_substrings_without_accent_sensitivity()
    {
        CollatorFilter filter = CollatorFilter.Create(new CultureInfo("en-US"));

        Assert.True(filter.Contains("Résumé", "resume"));
    }

    [Fact(DisplayName = "port: startsWith and endsWith compare the first and the last query.length code units, and an empty query matches every item")]
    [Trait("Requirement", "UTL-I18N-10")]
    [Trait("Requirement", "UTL-I18N-11")]
    [Trait("Requirement", "UTL-I18N-12")]
    public void StartsWith_and_endsWith_compare_the_first_and_last_code_units_and_an_empty_query_matches()
    {
        CollatorFilter filter = CollatorFilter.Create(new CultureInfo("en-US"));

        Assert.True(filter.StartsWith("Apple pie", "APPLE"));
        Assert.False(filter.StartsWith("Apple pie", "pie"));
        Assert.True(filter.EndsWith("Apple pie", "PIE"));
        Assert.False(filter.EndsWith("pie", "apple pie"));
        Assert.True(filter.Contains("Apple pie", string.Empty));
        Assert.True(filter.StartsWith(string.Empty, string.Empty));
        Assert.True(filter.EndsWith("Apple pie", string.Empty));
    }

    // ICU's `base` strength ignores width and kana type too, so they join the defaults on the collation table's evidence
    // (design point 3 of M5 track 4, settled by the orchestrator 2026-11-04): without them three rows differed.
    // Restated 2026-12-01 (the audit's AUT F2 and F6; ADR 01 decision 2's note of 2026-12-01): Intl's `usage: 'search'` and
    // `ignorePunctuation` belong to the comparer, the culture's search collation with ignorable punctuation, so
    // IgnoreSymbols, which also ignores symbols and currency signs, left the defaults.
    [Fact(DisplayName = "port: the default comparison is the culture's search collation with ignorable punctuation, ignoring case, non-spacing marks, kana type and width, and caller options replace the options")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void The_default_comparison_is_the_search_collation_with_ignorable_punctuation_and_caller_options_replace_the_options()
    {
        CultureInfo culture = new("en-US");
        CollatorFilter filter = CollatorFilter.Create(culture);

        Assert.Equal(CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth, filter.Options);
        Assert.True(filter.Contains("Jean-Luc", "jean luc"));
        Assert.False(filter.Contains("C++", "c#"));
        Assert.True(CollatorFilter.Create(new CultureInfo("cs-CZ")).Contains("Česko", "cesko"));
        Assert.False(CollatorFilter.Create(culture, CompareOptions.None).Contains("Résumé", "resume"));
        Assert.NotEqual(filter, CollatorFilter.Create(culture, CompareOptions.IgnoreCase));
    }

    [Theory(DisplayName = "port: the collation table row agrees with Intl.Collator")]
    [MemberData(nameof(Rows))]
    [Trait("Requirement", "UTL-I18N-09")]
    [Trait("Requirement", "UTL-ALG-05")]
    public void The_collation_table_row_agrees_with_Intl_Collator(string locale, string text, string query, string rowCase, bool contains, bool startsWith, bool endsWith)
    {
        CollatorFilter filter = CollatorFilter.Create(new CultureInfo(locale));
        Assert.Equal((contains, startsWith, endsWith), (filter.Contains(text, query), filter.StartsWith(text, query), filter.EndsWith(text, query)));
        Assert.False(string.IsNullOrEmpty(rowCase));
    }

    // 2026-12-01 (the audit's AUT F2; ADR 01 decision 2's note of 2026-12-01): Intl's usage and ignorePunctuation are BCP 47
    // keywords on the culture's tag, whose own extensions are dropped (Intl's usage overrides a `co` keyword).
    [Fact(DisplayName = "port: the search comparer's name is the culture's tag without its extensions, und for the invariant culture, with co-search and ka-shifted")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void The_search_comparers_name_is_the_tag_with_co_search_and_ka_shifted()
    {
        Assert.Equal("cs-CZ-u-co-search-ka-shifted", CollatorFilter.SearchName("cs-CZ"));
        Assert.Equal("zh-Hant-TW-u-co-search-ka-shifted", CollatorFilter.SearchName("zh-Hant-TW"));
        Assert.Equal("ja-JP-u-co-search-ka-shifted", CollatorFilter.SearchName("ja-JP-u-ca-japanese"));
        Assert.Equal("und-u-co-search-ka-shifted", CollatorFilter.SearchName(string.Empty));
        Assert.Equal("cs-CZ_search", CollatorFilter.Create(new CultureInfo("cs-CZ")).CompareInfo.Name);
        Assert.False(CollatorFilter.Create(new CultureInfo("cs-CZ")).Degraded);
        Assert.True(CollatorFilter.Create(CultureInfo.InvariantCulture).Contains("Jean-Luc", "jean luc"));
    }

    // 2026-12-01 (the brief's invariant-globalization clause; ADR 01 decision 2's note of 2026-12-01): a runtime that cannot
    // give the search comparer (invariant globalization throws CultureNotFoundException for its name) or gives one whose
    // keywords did not take keeps the culture's own comparer and the old options, symbols ignored for punctuation.
    [Fact(DisplayName = "port: without the culture's search collation the filter degrades to the culture's own comparison with symbols ignored, and says so")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void Without_the_search_collation_the_filter_degrades_to_the_cultures_own_comparison()
    {
        CultureInfo culture = new("en-US");

        (CompareInfo refused, bool refusedDegraded) = CollatorFilter.Resolve(culture, static name => throw new CultureNotFoundException(nameof(name), name, "no data"));
        (CompareInfo ignored, bool ignoredDegraded) = CollatorFilter.Resolve(culture, static _ => CultureInfo.GetCultureInfo("en-US").CompareInfo);
        (CompareInfo search, bool searchDegraded) = CollatorFilter.Resolve(culture, CompareInfo.GetCompareInfo);

        Assert.Same(culture.CompareInfo, refused);
        Assert.True(refusedDegraded);
        Assert.Same(culture.CompareInfo, ignored);
        Assert.True(ignoredDegraded);
        Assert.Equal("en-US_search", search.Name);
        Assert.False(searchDegraded);
        Assert.Equal(CollatorFilter.DefaultOptions | CompareOptions.IgnoreSymbols, CollatorFilter.DegradedOptions);
    }

    // The invariant-globalization run (ADR 01 decision 2's note of 2026-12-01): skipped in the main run, run by build-and-test's
    // step "Test (.NET, invariant globalization)", `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet test --project
    // tests/Iodine.Headless.Blazor.Tests --filter-method "*Under_invariant_globalization*"` (InvariantGlobalizationRun). There only
    // the invariant culture exists; the filter degrades without throwing, folds case only, and compares accents and
    // punctuation exactly.
    [Fact(DisplayName = "port: under invariant globalization the default filter degrades without throwing and folds case only")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void Under_invariant_globalization_the_default_filter_degrades_and_folds_case_only()
    {
        InvariantGlobalizationRun.Require();

        CollatorFilter filter = CollatorFilter.Create();

        Assert.True(filter.Degraded);
        Assert.True(CollatorFilter.IsDegraded());
        Assert.Same(CultureInfo.InvariantCulture.CompareInfo, filter.CompareInfo);
        Assert.True(filter.Contains("RESUME", "resume"));
        Assert.False(filter.Contains("Résumé", "resume"));
        Assert.False(filter.Contains("Jean-Luc", "jean luc"));
    }

    // The review of 2026-12-01 (hardening): the process-wide comparer cache is bounded; a culture past its capacity is resolved
    // on each use and still compares under its search collation.
    [Fact(DisplayName = "port: the comparer cache keeps at most its capacity, and a culture past it is resolved on each use")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void The_comparer_cache_keeps_at_most_its_capacity()
    {
        System.Collections.Concurrent.ConcurrentDictionary<string, CollatorFilter.SearchComparer> cache = new(StringComparer.Ordinal);
        CultureInfo czech = new("cs-CZ");

        CollatorFilter.SearchComparer first = CollatorFilter.ComparerOf(czech, cache, capacity: 2);
        CollatorFilter.ComparerOf(new CultureInfo("pl-PL"), cache, capacity: 2);
        CollatorFilter.SearchComparer past = CollatorFilter.ComparerOf(new CultureInfo("hu-HU"), cache, capacity: 2);

        Assert.Equal(2, cache.Count);
        Assert.False(cache.ContainsKey("hu-HU"));
        Assert.Equal("hu-HU_search", past.CompareInfo.Name);
        Assert.False(past.Degraded);
        Assert.Same(first, CollatorFilter.ComparerOf(czech, cache, capacity: 2));
        Assert.Equal(256, CollatorFilter.MaxCachedComparers);
    }

    public static TheoryData<string, string, string, string, bool, bool, bool> Rows()
    {
        TheoryData<string, string, string, string, bool, bool, bool> data = [];
        using JsonDocument table = JsonDocument.Parse(File.ReadAllText(TablePath()));
        foreach (JsonElement row in table.RootElement.GetProperty("rows").EnumerateArray())
        {
            data.Add(row.GetProperty("locale").GetString()!, row.GetProperty("text").GetString()!, row.GetProperty("query").GetString()!, row.GetProperty("case").GetString()!, row.GetProperty("contains").GetBoolean(), row.GetProperty("startsWith").GetBoolean(), row.GetProperty("endsWith").GetBoolean());
        }

        return data;
    }

    private static string TablePath() => Path.Combine(RepositoryRoot.Find(), "tests", "Iodine.Headless.Blazor.Tests", "ListValues", "Data", "collation-table.json");
}
