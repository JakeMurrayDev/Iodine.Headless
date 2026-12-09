using System.Collections.Concurrent;
using System.Globalization;

namespace Iodine.Headless.Blazor.Utilities;

// UTL-I18N-08..12, UTL-ALG-05 (internals/filter.ts; chosen by the user 2026-11-03, plan decision 10 (a)): Base UI's
// Intl.Collator(locale, { usage: 'search', sensitivity: 'base', ignorePunctuation: true }) is CompareInfo.Compare with
// IgnoreCase | IgnoreNonSpace | IgnoreKanaType | IgnoreWidth (ICU's `base` strength ignores width and kana type too; the last
// two joined on the collation table's evidence, design point 3 of M5 track 4, settled by the orchestrator 2026-11-04; ADR 01
// decision 2: equivalent, not byte-identical, with its notes of 2026-11-04 and 2026-12-01). The window is Base UI's:
// query.Length UTF-16 code units (UTL §10 item 6). Base UI caches a filter per locale and options; here the filter is a value
// over a CompareInfo cached per culture, so equal inputs give equal filters (design point 3 of M5 track 4, settled by the
// orchestrator 2026-11-04).
// 2026-12-01 (the audit's AUT F2 and F6; ADR 01 decision 2's note of 2026-12-01): `usage: 'search'` and `ignorePunctuation`
// are the comparer's own, as Intl makes them: the culture's CompareInfo under the BCP 47 keywords `co-search` (CLDR's search
// collation, which folds č to c in Czech and keeps ü apart from u in German) and `ka-shifted` (punctuation ignorable, ICU's
// alternate handling, which Intl's ignorePunctuation sets). IgnoreSymbols left the defaults: on ICU it also makes symbols and
// currency signs ignorable, which Intl does not. Where the runtime cannot give that comparer (invariant globalization, a
// culture name ICU refuses), the filter degrades to the culture's own CompareInfo with IgnoreSymbols, the old comparison,
// and says so through Degraded, which the default filters' parts write as a development warning once per session.
/// <summary>Matches a query against an item's text the way a list's filter does, under a culture's comparison.</summary>
internal readonly record struct CollatorFilter
{
    /// <summary>Specifies the comparison of Base UI's default collator on the search comparer: case, non-spacing marks, kana type and width are ignored.</summary>
    public const CompareOptions DefaultOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    /// <summary>Specifies the default comparison of a degraded filter, whose comparer ignores no punctuation of its own: symbols are ignored too.</summary>
    public const CompareOptions DegradedOptions = DefaultOptions | CompareOptions.IgnoreSymbols;

    // The review of 2026-12-01 (hardening): past this many cultures a comparer is resolved on each use instead of cached, so
    // a process that meets ever new culture names cannot grow the cache without bound.
    /// <summary>Specifies how many cultures' comparers the process keeps.</summary>
    internal const int MaxCachedComparers = 256;

    // One search comparer per culture name, for the process: a CompareInfo is immutable and thread-safe, and a culture's
    // comparer is what the runtime's data makes it. Keyed by the culture's CompareInfo name, which tells an alternate sort
    // (de-DE_phoneb) from its culture's, so a degraded entry keeps the culture's own comparer.
    private static readonly ConcurrentDictionary<string, SearchComparer> s_comparers = new(StringComparer.Ordinal);

    private CollatorFilter(CompareInfo compareInfo, CompareOptions options, bool degraded)
    {
        CompareInfo = compareInfo;
        Options = options;
        Degraded = degraded;
    }

    /// <summary>Gets the comparison of the filter's culture: its search collation with ignorable punctuation, or its own when <see cref="Degraded"/>.</summary>
    public CompareInfo CompareInfo { get; }

    /// <summary>Gets the options every comparison uses.</summary>
    public CompareOptions Options { get; }

    /// <summary>Gets a value indicating whether the runtime could not give the culture's search collation, so the filter compares under the culture's own collation.</summary>
    /// <value>
    /// <see langword="true"/> under invariant globalization, where the comparison is ordinal and folds case only, and for a
    /// culture whose name ICU refuses; <see langword="false"/> otherwise.
    /// </value>
    public bool Degraded { get; }

    /// <summary>Creates a filter for a culture.</summary>
    /// <param name="culture">The culture, or <see langword="null"/> for <see cref="CultureInfo.CurrentCulture"/>.</param>
    /// <param name="options">The options, which replace <see cref="DefaultOptions"/> whole; <see langword="null"/> for the default.</param>
    /// <returns>The filter.</returns>
    public static CollatorFilter Create(CultureInfo? culture = null, CompareOptions? options = null)
    {
        SearchComparer comparer = ComparerOf(culture ?? CultureInfo.CurrentCulture);
        return new(comparer.CompareInfo, options ?? (comparer.Degraded ? DegradedOptions : DefaultOptions), comparer.Degraded);
    }

    /// <summary>Gets a value indicating whether a culture's default filter is degraded (<see cref="Degraded"/>).</summary>
    /// <param name="culture">The culture, or <see langword="null"/> for <see cref="CultureInfo.CurrentCulture"/>.</param>
    /// <returns><see langword="true"/> when the runtime cannot give the culture's search collation.</returns>
    public static bool IsDegraded(CultureInfo? culture = null) => ComparerOf(culture ?? CultureInfo.CurrentCulture).Degraded;

    /// <summary>Gets a value indicating whether some window of the query's length in the text compares equal to the query.</summary>
    /// <param name="text">The item's text.</param>
    /// <param name="query">The query; an empty query matches every text.</param>
    /// <returns><see langword="true"/> when a window of <paramref name="query"/>'s length compares equal to it.</returns>
    public bool Contains(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
    {
        if (query.IsEmpty)
        {
            return true;
        }

        for (int i = 0; i <= text.Length - query.Length; i++)
        {
            if (CompareInfo.Compare(text.Slice(i, query.Length), query, Options) == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets a value indicating whether the text's first code units, as many as the query has, compare equal to the query.</summary>
    /// <param name="text">The item's text.</param>
    /// <param name="query">The query; an empty query matches every text.</param>
    /// <returns><see langword="true"/> when the text's start compares equal to <paramref name="query"/>.</returns>
    public bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> query) =>
        query.IsEmpty || CompareInfo.Compare(text[..Math.Min(text.Length, query.Length)], query, Options) == 0;

    /// <summary>Gets a value indicating whether the text is at least the query's length and its last code units compare equal to the query.</summary>
    /// <param name="text">The item's text.</param>
    /// <param name="query">The query; an empty query matches every text.</param>
    /// <returns><see langword="true"/> when the text's end compares equal to <paramref name="query"/>.</returns>
    public bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> query) =>
        query.IsEmpty || (text.Length >= query.Length && CompareInfo.Compare(text[^query.Length..], query, Options) == 0);

    // UTL-I18N-13: an item's text is its stringified label.
    /// <summary>Gets a value indicating whether some window of the query's length in an item's text compares equal to the query.</summary>
    /// <typeparam name="TItem">The type of the item.</typeparam>
    /// <param name="item">The item.</param>
    /// <param name="query">The query; an empty query matches every item.</param>
    /// <param name="itemToString">The item's text, or <see langword="null"/> for its invariant text.</param>
    /// <returns><see langword="true"/> when the item's text contains the query.</returns>
    public bool Contains<TItem>(TItem item, string query, Func<TItem, string>? itemToString) =>
        query.Length == 0 || Contains(ValueLabels.StringifyAsLabel(item, itemToString), query);

    /// <summary>Gets a value indicating whether an item's text starts with the query.</summary>
    /// <typeparam name="TItem">The type of the item.</typeparam>
    /// <param name="item">The item.</param>
    /// <param name="query">The query; an empty query matches every item.</param>
    /// <param name="itemToString">The item's text, or <see langword="null"/> for its invariant text.</param>
    /// <returns><see langword="true"/> when the item's text starts with the query.</returns>
    public bool StartsWith<TItem>(TItem item, string query, Func<TItem, string>? itemToString) =>
        query.Length == 0 || StartsWith(ValueLabels.StringifyAsLabel(item, itemToString), query);

    /// <summary>Gets a value indicating whether an item's text ends with the query.</summary>
    /// <typeparam name="TItem">The type of the item.</typeparam>
    /// <param name="item">The item.</param>
    /// <param name="query">The query; an empty query matches every item.</param>
    /// <param name="itemToString">The item's text, or <see langword="null"/> for its invariant text.</param>
    /// <returns><see langword="true"/> when the item's text ends with the query.</returns>
    public bool EndsWith<TItem>(TItem item, string query, Func<TItem, string>? itemToString) =>
        query.Length == 0 || EndsWith(ValueLabels.StringifyAsLabel(item, itemToString), query);

    /// <summary>Resolves a culture's search comparer, given how a CompareInfo is looked up by name.</summary>
    /// <param name="culture">The culture.</param>
    /// <param name="lookup">The lookup, <see cref="CompareInfo.GetCompareInfo(string)"/> outside the tests.</param>
    /// <returns>The comparer, and whether it degraded to the culture's own.</returns>
    internal static (CompareInfo CompareInfo, bool Degraded) Resolve(CultureInfo culture, Func<string, CompareInfo> lookup)
    {
        try
        {
            CompareInfo search = lookup(SearchName(culture.Name));

            // The keywords took effect: punctuation is ignorable (ka-shifted) and a mark folds (ICU's collation, not the ordinal
            // comparison of invariant globalization).
            if (search.Compare("a-b", "ab", DefaultOptions) == 0 && search.Compare("é", "e", DefaultOptions) == 0)
            {
                return (search, false);
            }
        }
        catch (CultureNotFoundException)
        {
            // Invariant globalization (only the invariant culture exists) or a name ICU refuses: the culture's own comparer.
        }

        return (culture.CompareInfo, true);
    }

    /// <summary>Gets the BCP 47 name of a culture's search comparer.</summary>
    /// <param name="name">The culture's name: a language tag, empty for the invariant culture.</param>
    /// <returns>The tag without its extensions, <c>und</c> for the invariant culture, with <c>-u-co-search-ka-shifted</c>.</returns>
    internal static string SearchName(string name)
    {
        // A singleton subtag (u, t, x and the rest) starts the extensions; Intl's usage overrides a `co` keyword in any case.
        int end = name.Length;
        for (int i = 0; i + 2 < name.Length; i++)
        {
            if (name[i] == '-' && name[i + 2] == '-')
            {
                end = i;
                break;
            }
        }

        return (end == 0 ? "und" : name[..end]) + "-u-co-search-ka-shifted";
    }

    /// <summary>Gets a culture's comparer from a cache, resolving and keeping it while the cache holds fewer than its capacity.</summary>
    /// <param name="culture">The culture.</param>
    /// <param name="cache">The cache, keyed by the culture's CompareInfo name.</param>
    /// <param name="capacity">How many comparers the cache keeps; a culture past it is resolved on each use.</param>
    /// <returns>The comparer.</returns>
    internal static SearchComparer ComparerOf(CultureInfo culture, ConcurrentDictionary<string, SearchComparer> cache, int capacity)
    {
        string key = culture.CompareInfo.Name;
        if (cache.TryGetValue(key, out SearchComparer? cached))
        {
            return cached;
        }

        (CompareInfo compareInfo, bool degraded) = Resolve(culture, CompareInfo.GetCompareInfo);
        SearchComparer resolved = new(compareInfo, degraded);
        if (cache.Count < capacity)
        {
            // A concurrent resolution of the same culture keeps the first; both are equal.
            return cache.GetOrAdd(key, resolved);
        }

        return resolved;
    }

    private static SearchComparer ComparerOf(CultureInfo culture) => ComparerOf(culture, s_comparers, MaxCachedComparers);

    /// <summary>Represents a culture's comparer and whether it degraded to the culture's own.</summary>
    /// <param name="CompareInfo">The comparer.</param>
    /// <param name="Degraded">Whether the runtime could not give the culture's search collation.</param>
    internal sealed record SearchComparer(CompareInfo CompareInfo, bool Degraded);
}
